using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Domain.Common;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Authentication;

public enum UserChangeResult
{
    Done,
    NotFound,

    /// <summary>Somebody else changed the account in the meantime.</summary>
    Conflict,

    /// <summary>People can change nothing of their own account here but the displayed name.</summary>
    OwnAccount,

    /// <summary>Without an active administrator nobody could manage accounts any more.</summary>
    LastAdministrator,
}

/// <summary>Account management by an administrator. Every change is audited.</summary>
public sealed class UserService(
    SmartTimetableDbContext context,
    IPasswordHasher<User> hasher,
    AuditTrail audit,
    TimeProvider clock)
{
    /// <param name="search">A part of the username or of the displayed name, also without accents.</param>
    public async Task<(IReadOnlyList<User> Users, int Total)> ListAsync(
        string? search, int skip, int take, CancellationToken cancellationToken)
    {
        var found = context.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            // SQLite cannot ignore accents, and a school has at most a few hundred accounts
            var names = await found
                .Select(user => new { user.Id, user.Username, user.DisplayName })
                .ToListAsync(cancellationToken);
            var ids = names
                .Where(item => SearchText.Contains(item.Username, search)
                    || SearchText.Contains(item.DisplayName, search))
                .Select(item => item.Id)
                .ToList();
            found = found.Where(user => ids.Contains(user.Id));
        }

        var users = await found
            .Include(user => user.Roles)
            .OrderBy(user => user.UsernameNormalized)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (users, await found.CountAsync(cancellationToken));
    }

    public Task<User?> FindAsync(long userId, CancellationToken cancellationToken) =>
        context.Users.AsNoTracking()
            .Include(user => user.Roles)
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

    /// <returns>The new account, or nothing when the username is taken.</returns>
    public async Task<User?> CreateAsync(
        long actorId,
        string username,
        string displayName,
        string password,
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken)
    {
        var user = new User(
            username, hasher.HashPassword(null!, password), displayName.Trim(), clock.GetUtcNow().UtcDateTime);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (await context.Users.AnyAsync(
            item => item.UsernameNormalized == user.UsernameNormalized, cancellationToken))
        {
            return null;
        }

        await SetRolesAsync(user, roles, cancellationToken);
        context.Users.Add(user);
        await context.SaveChangesAsync(cancellationToken);
        audit.Add(
            AuditActions.UserCreated,
            actorId,
            nameof(User),
            user.Id,
            newValue: new { user.Username, Roles = CodesOf(user) });
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return user;
    }

    public Task<UserChangeResult> SetActiveAsync(
        long actorId, long userId, int version, bool isActive, CancellationToken cancellationToken) =>
        ChangeAsync(actorId, userId, version, user =>
        {
            if (user.IsActive != isActive)
            {
                user.IsActive = isActive;
                user.EndSessions();
                audit.Add(
                    isActive ? AuditActions.UserActivated : AuditActions.UserDeactivated,
                    actorId,
                    nameof(User),
                    userId);
            }

            return Task.CompletedTask;
        }, cancellationToken);

    public async Task<UserChangeResult> ChangeDetailsAsync(
        long actorId,
        long userId,
        int version,
        string displayName,
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken)
    {
        // Roles that change after this check also change the version, so the save below refuses them
        if (actorId == userId
            && await FindAsync(userId, cancellationToken) is { } own
            && !roles.ToHashSet().SetEquals(CodesOf(own)))
        {
            return UserChangeResult.OwnAccount;
        }

        return await ChangeUncheckedAsync(userId, version, async user =>
        {
            if (user.DisplayName != displayName.Trim())
            {
                // Without the names: the audit log cannot be corrected later and so holds no personal names
                user.DisplayName = displayName.Trim();
                audit.Add(AuditActions.UserNameChanged, actorId, nameof(User), userId);
            }

            var before = CodesOf(user);
            await SetRolesAsync(user, roles, cancellationToken);
            var after = CodesOf(user);
            if (!before.SequenceEqual(after))
            {
                user.EndSessions();
                audit.Add(AuditActions.UserRolesChanged, actorId, nameof(User), userId, before, after);
            }
        }, cancellationToken);
    }

    public Task<UserChangeResult> ResetPasswordAsync(
        long actorId, long userId, int version, string password, CancellationToken cancellationToken)
    {
        var hash = hasher.HashPassword(null!, password);
        return ChangeAsync(actorId, userId, version, user =>
        {
            user.ResetPassword(hash);
            audit.Add(AuditActions.PasswordReset, actorId, nameof(User), userId);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    private async Task<UserChangeResult> ChangeAsync(
        long actorId, long userId, int version, Func<User, Task> change, CancellationToken cancellationToken) =>
        actorId == userId
            ? UserChangeResult.OwnAccount
            : await ChangeUncheckedAsync(userId, version, change, cancellationToken);

    /// <summary>The caller decides whether people may do this to their own account.</summary>
    private async Task<UserChangeResult> ChangeUncheckedAsync(
        long userId, int version, Func<User, Task> change, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var user = await context.Users
            .Include(item => item.Roles)
            .SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return UserChangeResult.NotFound;
        }

        if (user.RowVersion != version)
        {
            return UserChangeResult.Conflict;
        }

        await change(user);
        await context.SaveChangesAsync(cancellationToken);

        // Matters when two administrators deactivate each other at the same moment
        if (!await context.Users.AnyAsync(
            item => item.IsActive && item.Roles.Any(role => role.Code == RoleCodes.SystemAdmin),
            cancellationToken))
        {
            return UserChangeResult.LastAdministrator;
        }

        await transaction.CommitAsync(cancellationToken);
        return UserChangeResult.Done;
    }

    private async Task SetRolesAsync(
        User user, IReadOnlyCollection<string> codes, CancellationToken cancellationToken)
    {
        var wanted = await context.Roles.Where(role => codes.Contains(role.Code)).ToListAsync(cancellationToken);
        foreach (var role in user.Roles.Except(wanted).ToList())
        {
            user.Roles.Remove(role);
        }

        foreach (var role in wanted.Except(user.Roles).ToList())
        {
            user.Roles.Add(role);
        }
    }

    private static string[] CodesOf(User user) => [.. user.Roles.Select(role => role.Code).Order()];
}

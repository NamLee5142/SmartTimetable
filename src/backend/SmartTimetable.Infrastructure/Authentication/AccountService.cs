using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Authentication;

/// <summary>First-run setup, sign-in and password changes. Every important step is audited.</summary>
public sealed class AccountService(
    SmartTimetableDbContext context,
    IPasswordHasher<User> hasher,
    TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken) =>
        !await context.Users.AnyAsync(cancellationToken);

    /// <summary>Creates the first administrator.</summary>
    /// <returns>False when an account already exists.</returns>
    public async Task<bool> SetUpAsync(
        string username, string displayName, string password, CancellationToken cancellationToken)
    {
        var user = new User(username, hasher.HashPassword(null!, password), displayName.Trim(), Now)
        {
            MustChangePassword = false,
        };

        // SQLite allows one write transaction at a time, so two calls cannot both find an empty table
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await IsSetupRequiredAsync(cancellationToken))
        {
            return false;
        }

        user.Roles.Add(await context.Roles.SingleAsync(
            role => role.Code == RoleCodes.SystemAdmin, cancellationToken));
        context.Users.Add(user);
        await context.SaveChangesAsync(cancellationToken);
        Audit(AuditActions.SetupCompleted, user, user.Id);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <returns>The account, or nothing. The reason is not revealed, so usernames cannot be guessed.</returns>
    public async Task<User?> LoginAsync(string username, string password, CancellationToken cancellationToken)
    {
        var normalized = User.NormalizeUsername(username);
        var user = await context.Users.AsNoTracking()
            .SingleOrDefaultAsync(item => item.UsernameNormalized == normalized, cancellationToken);
        if (user is null)
        {
            // Takes as long as checking a real password
            hasher.HashPassword(null!, password);
            return null;
        }

        return await AttemptAsync(
            user, password, item => Audit(AuditActions.LoginSucceeded, item, item.Id), cancellationToken);
    }

    /// <returns>The account with its new security stamp, or nothing when the current password is wrong.</returns>
    public async Task<User?> ChangePasswordAsync(
        long userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var user = await context.Users.AsNoTracking().SingleAsync(item => item.Id == userId, cancellationToken);
        var newHash = hasher.HashPassword(user, newPassword);
        return await AttemptAsync(
            user,
            currentPassword,
            item =>
            {
                item.ChangePassword(newHash);
                Audit(AuditActions.PasswordChanged, item, item.Id);
            },
            cancellationToken);
    }

    public async Task RecordLogoutAsync(long userId, CancellationToken cancellationToken)
    {
        var user = await context.Users.SingleAsync(item => item.Id == userId, cancellationToken);
        Audit(AuditActions.LoggedOut, user, userId);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Loads an active account with its roles and permissions.</summary>
    /// <param name="securityStamp">Sessions with an older stamp are no longer valid.</param>
    public Task<User?> FindSessionUserAsync(
        long userId, string securityStamp, CancellationToken cancellationToken) =>
        context.Users.AsNoTracking()
            .Include(user => user.Roles)
            .ThenInclude(role => role.Permissions)
            .AsSplitQuery()
            .SingleOrDefaultAsync(
                user => user.Id == userId && user.IsActive && user.SecurityStamp == securityStamp,
                cancellationToken);

    /// <summary>
    /// Checks a password and counts failures. The slow hash runs before the transaction, but the result
    /// is judged inside it, so many guesses sent at the same time cannot avoid the lockout.
    /// </summary>
    private async Task<User?> AttemptAsync(
        User known, string password, Action<User> onSuccess, CancellationToken cancellationToken)
    {
        var isCorrect = hasher.VerifyHashedPassword(known, known.PasswordHash, password)
            != PasswordVerificationResult.Failed;

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var user = await context.Users.SingleAsync(item => item.Id == known.Id, cancellationToken);
        if (!user.IsActive || user.IsLockedOut(Now) || user.PasswordHash != known.PasswordHash)
        {
            return null;
        }

        if (isCorrect)
        {
            user.ClearFailedLogins();
            onSuccess(user);
        }
        else
        {
            // The person is not proven to be the owner, so no actor is recorded
            Audit(AuditActions.LoginFailed, user, actorId: null);
            if (user.RegisterFailedLogin(Now))
            {
                Audit(AuditActions.AccountLocked, user, actorId: null);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return isCorrect ? user : null;
    }

    private void Audit(string action, User user, long? actorId) => context.AuditLogs.Add(new AuditLog
    {
        OccurredAt = Now,
        Action = action,
        ActorUserId = actorId,
        EntityType = nameof(User),
        EntityId = user.Id,
    });
}

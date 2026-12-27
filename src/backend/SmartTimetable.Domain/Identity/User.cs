using System.Text;
using SmartTimetable.Domain.Common;

namespace SmartTimetable.Domain.Identity;

/// <summary>An account that can sign in. Accounts are deactivated, never deleted.</summary>
public sealed class User(string username, string passwordHash, string displayName, DateTime createdAt)
    : IVersioned
{
    public const int MaxFailedLogins = 5;

    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public long Id { get; private set; }

    public string Username { get; private set; } = username.Trim();

    /// <summary>Makes usernames unique regardless of upper and lower case.</summary>
    public string UsernameNormalized { get; private set; } = NormalizeUsername(username);

    public string PasswordHash { get; private set; } = passwordHash;

    public string DisplayName { get; set; } = displayName;

    public bool MustChangePassword { get; set; } = true;

    /// <summary>Changing this value ends all existing sessions of the account.</summary>
    public string SecurityStamp { get; private set; } = Guid.NewGuid().ToString("N");

    public int FailedLoginCount { get; private set; }

    public DateTime? LockoutUntil { get; private set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; private set; } = createdAt;

    public int RowVersion { get; private set; } = 1;

    public ICollection<Role> Roles { get; } = [];

    public bool IsLockedOut(DateTime now) => now < LockoutUntil;

    /// <returns>True when this failure locks the account.</returns>
    public bool RegisterFailedLogin(DateTime now)
    {
        FailedLoginCount++;
        if (FailedLoginCount < MaxFailedLogins)
        {
            return false;
        }

        FailedLoginCount = 0;
        LockoutUntil = now + LockoutDuration;
        return true;
    }

    public void ClearFailedLogins()
    {
        FailedLoginCount = 0;
        LockoutUntil = null;
    }

    /// <summary>Also ends every existing session of the account.</summary>
    public void ChangePassword(string passwordHash)
    {
        PasswordHash = passwordHash;
        MustChangePassword = false;
        EndSessions();
    }

    /// <summary>Sets a password chosen by somebody else, which the person must replace.</summary>
    public void ResetPassword(string passwordHash)
    {
        ChangePassword(passwordHash);
        MustChangePassword = true;
        ClearFailedLogins();
    }

    public void EndSessions() => SecurityStamp = Guid.NewGuid().ToString("N");

    public static string NormalizeUsername(string username)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        return username.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}

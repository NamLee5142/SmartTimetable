using System.Text;
using SmartTimetable.Domain.Common;

namespace SmartTimetable.Domain.Identity;

/// <summary>An account that can sign in. Accounts are deactivated, never deleted.</summary>
public sealed class User(string username, string passwordHash, string displayName, DateTime createdAt)
    : IVersioned
{
    public long Id { get; private set; }

    public string Username { get; private set; } = username.Trim();

    /// <summary>Makes usernames unique regardless of upper and lower case.</summary>
    public string UsernameNormalized { get; private set; } = NormalizeUsername(username);

    public string PasswordHash { get; set; } = passwordHash;

    public string DisplayName { get; set; } = displayName;

    public bool MustChangePassword { get; set; } = true;

    /// <summary>Changing this value ends all existing sessions of the account.</summary>
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");

    public int FailedLoginCount { get; set; }

    public DateTime? LockoutUntil { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; private set; } = createdAt;

    public int RowVersion { get; private set; } = 1;

    public ICollection<Role> Roles { get; } = [];

    public static string NormalizeUsername(string username)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        return username.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}

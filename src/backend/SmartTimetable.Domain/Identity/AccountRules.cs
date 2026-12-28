namespace SmartTimetable.Domain.Identity;

/// <summary>Checks what a person types for an account. Each check returns an error code or nothing.</summary>
public static class AccountRules
{
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 50;
    public const int MaxDisplayNameLength = 100;
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    public static string? CheckUsername(string? username)
    {
        var trimmed = username?.Trim() ?? "";
        return trimmed.Length is < MinUsernameLength or > MaxUsernameLength ? "length"
            : trimmed.Any(letter => char.IsWhiteSpace(letter) || char.IsControl(letter)) ? "characters"
            : null;
    }

    public static string? CheckDisplayName(string? displayName) =>
        string.IsNullOrWhiteSpace(displayName) || displayName.Trim().Length > MaxDisplayNameLength
            ? "length"
            : null;

    public static string? CheckRoles(IReadOnlyCollection<string>? roles) =>
        roles is null or { Count: 0 } ? "required"
        : !roles.All(RoleCodes.All.Contains) ? "unknown"
        : null;

    /// <summary>Length matters more than mixed characters, so no character types are required.</summary>
    public static string? CheckNewPassword(string? password, string? username) =>
        password is null || password.Length is < MinPasswordLength or > MaxPasswordLength ? "length"
        : string.IsNullOrWhiteSpace(password) ? "blank"
        : string.Equals(password.Trim(), username?.Trim(), StringComparison.OrdinalIgnoreCase) ? "same_as_username"
        : null;
}

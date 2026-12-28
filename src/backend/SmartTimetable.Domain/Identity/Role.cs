namespace SmartTimetable.Domain.Identity;

/// <summary>A fixed set of permissions. The code only checks permissions, never roles.</summary>
public sealed class Role
{
    public long Id { get; init; }

    public required string Code { get; init; }

    public required string Name { get; init; }

    public ICollection<Permission> Permissions { get; } = [];
}

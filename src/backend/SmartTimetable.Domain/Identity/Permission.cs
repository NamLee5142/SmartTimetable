namespace SmartTimetable.Domain.Identity;

public sealed class Permission
{
    public long Id { get; init; }

    public required string Code { get; init; }

    public string? Description { get; init; }
}

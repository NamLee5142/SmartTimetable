namespace SmartTimetable.Domain.Auditing;

/// <summary>One append-only record of an important action. Never store passwords or tokens here.</summary>
public sealed class AuditLog
{
    public long Id { get; private set; }

    public required DateTime OccurredAt { get; init; }

    /// <summary>Empty for actions of the system itself.</summary>
    public long? ActorUserId { get; init; }

    public required string Action { get; init; }

    public string? EntityType { get; init; }

    public long? EntityId { get; init; }

    public string? OldValue { get; init; }

    public string? NewValue { get; init; }

    public string? Reason { get; init; }

    public string? CorrelationId { get; init; }
}

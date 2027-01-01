using Microsoft.EntityFrameworkCore;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Audit;

/// <param name="Until">Records at this time or later are left out.</param>
public sealed record AuditLogFilter(
    string? Action, string? EntityType, long? EntityId, DateTime? From, DateTime? Until);

/// <param name="EntityName">What the record is called today.</param>
public sealed record AuditLogEntry(
    long Id,
    DateTime OccurredAt,
    long? ActorUserId,
    string? ActorUsername,
    string Action,
    string? EntityType,
    long? EntityId,
    string? EntityName,
    string? OldValue,
    string? NewValue,
    string? Reason,
    string? CorrelationId);

/// <param name="Names">The names of all records in the values, by type and id.</param>
public sealed record AuditLogPage(
    IReadOnlyList<AuditLogEntry> Items,
    int Total,
    IReadOnlyDictionary<string, Dictionary<long, string>> Names);

public sealed class AuditLogReader(SmartTimetableDbContext context)
{
    /// <returns>One page, newest first, and the number of all matching records.</returns>
    public async Task<AuditLogPage> ReadAsync(
        AuditLogFilter filter, int skip, int take, CancellationToken cancellationToken)
    {
        var logs = context.AuditLogs.AsNoTracking();
        if (filter.Action is { } action)
        {
            logs = logs.Where(log => log.Action == action);
        }

        if (filter.EntityType is { } entityType)
        {
            logs = logs.Where(log => log.EntityType == entityType);
        }

        if (filter.EntityId is { } entityId)
        {
            logs = logs.Where(log => log.EntityId == entityId);
        }

        if (filter.From is { } from)
        {
            logs = logs.Where(log => log.OccurredAt >= from);
        }

        if (filter.Until is { } until)
        {
            logs = logs.Where(log => log.OccurredAt < until);
        }

        var entries = await logs
            .OrderByDescending(log => log.Id)
            .Skip(skip)
            .Take(take)
            .Select(log => new AuditLogEntry(
                log.Id,
                log.OccurredAt,
                log.ActorUserId,
                context.Users.Where(user => user.Id == log.ActorUserId)
                    .Select(user => user.Username).FirstOrDefault(),
                log.Action,
                log.EntityType,
                log.EntityId,
                null,
                log.OldValue,
                log.NewValue,
                log.Reason,
                log.CorrelationId))
            .ToListAsync(cancellationToken);

        var wanted = new AuditNames(context);
        foreach (var entry in entries)
        {
            wanted.Want(entry.EntityType, entry.EntityId);
            wanted.WantAllIn(entry.OldValue);
            wanted.WantAllIn(entry.NewValue);
        }

        var names = await wanted.FindAsync(cancellationToken);
        return new AuditLogPage(
            [
                .. entries.Select(entry => entry with
                {
                    EntityName = names.GetValueOrDefault(entry.EntityType ?? "")
                        ?.GetValueOrDefault(entry.EntityId ?? 0),
                }),
            ],
            await logs.CountAsync(cancellationToken),
            names);
    }
}

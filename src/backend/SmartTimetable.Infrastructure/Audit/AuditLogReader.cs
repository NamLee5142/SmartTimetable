using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Audit;

/// <param name="Until">Records at this time or later are left out.</param>
public sealed record AuditLogFilter(
    string? Action, string? EntityType, long? EntityId, DateTime? From, DateTime? Until);

/// <param name="EntityName">The username when the record is about an account.</param>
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

public sealed class AuditLogReader(SmartTimetableDbContext context)
{
    /// <returns>One page, newest first, and the number of all matching records.</returns>
    public async Task<(IReadOnlyList<AuditLogEntry> Entries, int Total)> ReadAsync(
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
                context.Users.Where(user => log.EntityType == nameof(User) && user.Id == log.EntityId)
                    .Select(user => user.Username).FirstOrDefault(),
                log.OldValue,
                log.NewValue,
                log.Reason,
                log.CorrelationId))
            .ToListAsync(cancellationToken);
        return (entries, await logs.CountAsync(cancellationToken));
    }
}

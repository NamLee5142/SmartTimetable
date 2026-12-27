using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Paging;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Audit;

namespace SmartTimetable.Api.Audit;

/// <summary>Audit records can only be read. The database refuses to change them.</summary>
public static class AuditLogEndpoints
{
    public static void MapAuditLogs(this IEndpointRouteBuilder api) => api
        .MapGet("/audit-logs", async (
            string? action,
            string? entityType,
            long? entityId,
            DateTimeOffset? from,
            DateTimeOffset? until,
            [AsParameters] PageRequest page,
            AuditLogReader reader,
            CancellationToken cancellationToken) =>
        {
            var filter = new AuditLogFilter(action, entityType, entityId, from?.UtcDateTime, until?.UtcDateTime);
            var (entries, total) = await reader.ReadAsync(filter, page.Skip, page.Take, cancellationToken);
            return new Page<AuditLogEntry>(entries, total);
        })
        .RequirePermission(PermissionCodes.AuditRead);
}

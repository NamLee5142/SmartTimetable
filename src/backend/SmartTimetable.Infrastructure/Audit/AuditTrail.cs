using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Audit;

/// <summary>
/// Adds audit records to the current unit of work, so an action and its record are saved together.
/// Never pass passwords or tokens.
/// </summary>
public sealed class AuditTrail(SmartTimetableDbContext context, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        // Keeps Vietnamese text readable
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper) },
    };

    public void Add(
        string action,
        long? actorId,
        string entityType,
        long entityId,
        object? oldValue = null,
        object? newValue = null) => context.AuditLogs.Add(new AuditLog
        {
            OccurredAt = clock.GetUtcNow().UtcDateTime,
            Action = action,
            ActorUserId = actorId,
            EntityType = entityType,
            EntityId = entityId,
            OldValue = ToJson(oldValue),
            NewValue = ToJson(newValue),

            // The same id is in the log file and in error responses
            CorrelationId = Activity.Current?.TraceId.ToString(),
        });

    private static string? ToJson(object? value) => value is null ? null : JsonSerializer.Serialize(value, Json);
}

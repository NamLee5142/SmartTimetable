using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Changes;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Academic;

public sealed record SchoolRuleValues(RuleType Type, int? Weight, bool IsActive, RuleParameters Parameters);

/// <param name="Values">Empty while the school has not set up the rule.</param>
/// <param name="Version">0 while the school has not set up the rule.</param>
public sealed record SchoolRuleRow(SchoolRuleDefinition Definition, SchoolRuleValues? Values, int Version);

/// <summary>The scheduling rules that a school sets up for itself in each semester.</summary>
public sealed class SchoolRuleService(SmartTimetableDbContext context, AuditTrail audit, TimeProvider clock)
{
    private const int DataSchemaVersion = 1;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper) },
    };

    /// <returns>Every rule of the catalogue, or nothing for an unknown semester.</returns>
    public async Task<IReadOnlyList<SchoolRuleRow>?> ListAsync(long semesterId, CancellationToken cancellationToken)
    {
        if (!await context.Semesters.AnyAsync(semester => semester.Id == semesterId, cancellationToken))
        {
            return null;
        }

        var rules = await context.SchoolRules.AsNoTracking()
            .Where(rule => rule.SemesterId == semesterId)
            .ToDictionaryAsync(rule => rule.RuleCode, cancellationToken);
        return
        [
            .. SchoolRuleCatalogue.All.Select(definition => rules.TryGetValue(definition.Code, out var rule)
                ? new SchoolRuleRow(definition, ValuesOf(rule), rule.RowVersion)
                : new SchoolRuleRow(definition, null, 0)),
        ];
    }

    /// <param name="version">0 when the school has not set up the rule.</param>
    public async Task<ChangeResult> SaveAsync(
        long actorId,
        long semesterId,
        string code,
        int version,
        SchoolRuleValues values,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var semester = await context.Semesters.AsNoTracking()
            .Include(item => item.Sessions).ThenInclude(session => session.Slots)
            .SingleOrDefaultAsync(item => item.Id == semesterId, cancellationToken);
        if (semester is null)
        {
            return ChangeResult.NotFound("semester_not_found");
        }

        if (SchoolRuleCatalogue.All.SingleOrDefault(item => item.Code == code) is not { } definition)
        {
            return ChangeResult.NotFound("school_rule_not_found");
        }

        var rule = await context.SchoolRules.SingleOrDefaultAsync(
            item => item.SemesterId == semesterId && item.RuleCode == code, cancellationToken);
        if ((rule?.RowVersion ?? 0) != version)
        {
            return ChangeResult.Outdated;
        }

        var week = semester.Sessions
            .SelectMany(
                session => session.Slots,
                (session, slot) => new RuleSlot(session.DayOfWeek, session.Session, slot.PeriodIndex))
            .ToHashSet();
        var subjects = await context.Subjects.Select(subject => subject.Id).ToHashSetAsync(cancellationToken);
        if (SchoolRuleCatalogue.Check(definition, values.Type, values.Weight, values.Parameters, week, subjects)
            is { } wrong)
        {
            return ChangeResult.Invalid(wrong.Field, wrong.Code);
        }

        values = values with { Parameters = SchoolRuleCatalogue.Normalize(definition, values.Parameters) };
        var data = JsonSerializer.Serialize(values.Parameters, Json);
        var before = rule is null ? null : Summarize(rule);
        if (rule is null)
        {
            rule = new SchoolRule
            {
                SemesterId = semesterId,
                RuleCode = code,
                RuleType = values.Type,
                DataSchemaVersion = DataSchemaVersion,
                RuleData = data,
                CreatedBy = actorId,
                CreatedAt = clock.GetUtcNow().UtcDateTime,
            };
            context.SchoolRules.Add(rule);
        }

        rule.RuleType = values.Type;
        rule.Weight = values.Weight;
        rule.IsActive = values.IsActive;
        rule.DataSchemaVersion = DataSchemaVersion;
        rule.RuleData = data;
        await context.SaveChangesAsync(cancellationToken);

        var after = Summarize(rule);
        if (before != after)
        {
            audit.Add(AuditActions.SchoolRuleChanged, actorId, nameof(SchoolRule), rule.Id, before, after);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(rule.Id);
    }

    /// <summary>The caller saves the change.</summary>
    internal async Task CopyAsync(
        long actorId, long sourceId, long semesterId, CancellationToken cancellationToken)
    {
        var rules = await context.SchoolRules.AsNoTracking()
            .Where(rule => rule.SemesterId == sourceId)
            .ToListAsync(cancellationToken);
        context.SchoolRules.AddRange(rules.Select(rule => new SchoolRule
        {
            SemesterId = semesterId,
            RuleCode = rule.RuleCode,
            RuleType = rule.RuleType,
            DataSchemaVersion = rule.DataSchemaVersion,
            RuleData = rule.RuleData,
            Weight = rule.Weight,
            IsActive = rule.IsActive,
            CreatedBy = actorId,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        }));
    }

    private static SchoolRuleValues ValuesOf(SchoolRule rule) => new(
        rule.RuleType,
        rule.Weight,
        rule.IsActive,
        JsonSerializer.Deserialize<RuleParameters>(rule.RuleData, Json)!);

    private static RuleSummary Summarize(SchoolRule rule) =>
        new(rule.SemesterId, rule.RuleCode, rule.RuleType, rule.Weight, rule.IsActive, rule.RuleData);

    private sealed record RuleSummary(
        long SemesterId, string Code, RuleType Type, int? Weight, bool IsActive, string Parameters);
}

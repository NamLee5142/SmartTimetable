namespace SmartTimetable.Domain.Academic;

/// <summary>
/// A period by its place in the week. Unlike an id it stays correct when the rule is copied to another semester.
/// </summary>
public sealed record RuleSlot(int DayOfWeek, Session? Session, int Period);

public sealed record SubjectSlots(long SubjectId, IReadOnlyList<RuleSlot>? Slots);

/// <summary>Every rule uses only the parameters that belong to it.</summary>
public sealed record RuleParameters(
    IReadOnlyList<RuleSlot>? Slots = null,
    IReadOnlyList<SubjectSlots>? SubjectSlots = null,
    IReadOnlyList<long>? SubjectIds = null,
    int? MaxLessonsPerDay = null);

public enum RuleParameterKind
{
    None,
    Slots,
    SubjectSlots,
    SubjectIds,
    MaxLessonsPerDay,
}

public sealed record SchoolRuleDefinition(
    string Code, RuleParameterKind Parameter, IReadOnlyList<RuleType> AllowedTypes);

/// <summary>The rules a school can switch on. Rules that always apply are part of the solver instead.</summary>
public static class SchoolRuleCatalogue
{
    public const int MaxWeight = 100;

    public static readonly IReadOnlyList<SchoolRuleDefinition> All =
    [
        // The whole school is free in these periods
        new("S01", RuleParameterKind.Slots, [RuleType.Hard]),

        // A subject is not taught in these periods
        new("S02", RuleParameterKind.SubjectSlots, [RuleType.Hard, RuleType.Soft]),

        // A subject should be taught in these periods
        new("S03", RuleParameterKind.SubjectSlots, [RuleType.Soft]),

        // Every teacher has at most this many lessons a day
        new("S04", RuleParameterKind.MaxLessonsPerDay, [RuleType.Hard, RuleType.Soft]),

        // The lessons of these subjects are spread over many days
        new("S05", RuleParameterKind.SubjectIds, [RuleType.Soft]),

        // Teachers have few free periods between their lessons
        new("S06", RuleParameterKind.None, [RuleType.Soft]),
    ];

    /// <param name="week">All periods of the semester.</param>
    /// <param name="subjects">All known subjects.</param>
    /// <returns>The first wrong field with its code, or nothing.</returns>
    public static (string Field, string Code)? Check(
        SchoolRuleDefinition rule,
        RuleType type,
        int? weight,
        RuleParameters parameters,
        IReadOnlySet<RuleSlot> week,
        IReadOnlySet<long> subjects)
    {
        if (!rule.AllowedTypes.Contains(type))
        {
            return ("type", "not_allowed");
        }

        if (type == RuleType.Hard && weight is not null)
        {
            return ("weight", "not_allowed");
        }

        if (type == RuleType.Soft && weight is null or < 1 or > MaxWeight)
        {
            return ("weight", "range");
        }

        return rule.Parameter switch
        {
            RuleParameterKind.Slots => CheckSlots("parameters.slots", parameters.Slots, week),
            RuleParameterKind.SubjectSlots => CheckSubjectSlots(parameters.SubjectSlots, week, subjects),
            RuleParameterKind.SubjectIds => CheckSubjects(parameters.SubjectIds, subjects),
            RuleParameterKind.MaxLessonsPerDay =>
                parameters.MaxLessonsPerDay is null or < 1 or > AssignmentRules.MaxLessonsPerDay
                    ? ("parameters.maxLessonsPerDay", "range")
                    : null,
            _ => null,
        };
    }

    /// <summary>Leaves out parameters of other rules and repeated values, in a fixed order.</summary>
    /// <param name="parameters">Already checked.</param>
    public static RuleParameters Normalize(SchoolRuleDefinition rule, RuleParameters parameters) =>
        rule.Parameter switch
        {
            RuleParameterKind.Slots => new RuleParameters(Slots: InOrder(parameters.Slots!)),
            RuleParameterKind.SubjectSlots => new RuleParameters(SubjectSlots:
            [
                .. parameters.SubjectSlots!
                    .OrderBy(item => item.SubjectId)
                    .Select(item => item with { Slots = InOrder(item.Slots!) }),
            ]),
            RuleParameterKind.SubjectIds =>
                new RuleParameters(SubjectIds: [.. parameters.SubjectIds!.Distinct().Order()]),
            RuleParameterKind.MaxLessonsPerDay => new RuleParameters(MaxLessonsPerDay: parameters.MaxLessonsPerDay),
            _ => new RuleParameters(),
        };

    private static (string Field, string Code)? CheckSlots(
        string field, IReadOnlyList<RuleSlot>? slots, IReadOnlySet<RuleSlot> week) =>
        slots is not { Count: > 0 } ? (field, "required")
        : !slots.All(slot => slot is not null && week.Contains(slot)) ? (field, "unknown")
        : null;

    private static (string Field, string Code)? CheckSubjectSlots(
        IReadOnlyList<SubjectSlots>? rows, IReadOnlySet<RuleSlot> week, IReadOnlySet<long> subjects)
    {
        const string Field = "parameters.subjectSlots";
        if (rows is not { Count: > 0 })
        {
            return (Field, "required");
        }

        var seen = new HashSet<long>();
        for (var index = 0; index < rows.Count; index++)
        {
            var field = $"{Field}[{index}]";
            if (rows[index] is not { } row || !subjects.Contains(row.SubjectId))
            {
                return ($"{field}.subjectId", "unknown");
            }

            if (!seen.Add(row.SubjectId))
            {
                return ($"{field}.subjectId", "duplicate");
            }

            if (CheckSlots($"{field}.slots", row.Slots, week) is { } wrong)
            {
                return wrong;
            }
        }

        return null;
    }

    private static (string Field, string Code)? CheckSubjects(
        IReadOnlyList<long>? ids, IReadOnlySet<long> subjects) =>
        ids is not { Count: > 0 } ? ("parameters.subjectIds", "required")
        : !ids.All(subjects.Contains) ? ("parameters.subjectIds", "unknown")
        : null;

    private static List<RuleSlot> InOrder(IReadOnlyList<RuleSlot> slots) =>
    [
        .. slots.Distinct().OrderBy(slot => slot.DayOfWeek).ThenBy(slot => slot.Session).ThenBy(slot => slot.Period),
    ];
}

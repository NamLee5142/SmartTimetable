using SmartTimetable.Domain.Academic;

namespace SmartTimetable.UnitTests;

public sealed class SchoolRuleCatalogueTests
{
    private static readonly RuleSlot Monday1 = new(1, Session.Morning, 1);
    private static readonly RuleSlot Monday2 = new(1, Session.Morning, 2);
    private static readonly HashSet<RuleSlot> Week = [Monday1, Monday2];
    private static readonly HashSet<long> Subjects = [1, 2];

    [Theory]
    [InlineData("S01", RuleType.Soft, 50, "type", "not_allowed")]
    [InlineData("S03", RuleType.Hard, null, "type", "not_allowed")]
    [InlineData("S06", RuleType.Hard, null, "type", "not_allowed")]
    [InlineData("S04", RuleType.Hard, 50, "weight", "not_allowed")]
    [InlineData("S06", RuleType.Soft, null, "weight", "range")]
    [InlineData("S06", RuleType.Soft, 0, "weight", "range")]
    [InlineData("S06", RuleType.Soft, 101, "weight", "range")]
    [InlineData("S01", RuleType.Hard, null, "parameters.slots", "required")]
    [InlineData("S02", RuleType.Hard, null, "parameters.subjectSlots", "required")]
    [InlineData("S04", RuleType.Hard, null, "parameters.maxLessonsPerDay", "range")]
    [InlineData("S05", RuleType.Soft, 1, "parameters.subjectIds", "required")]
    public void Type_weight_and_parameters_are_required(
        string code, RuleType type, int? weight, string field, string error) =>
        Assert.Equal((field, error), Check(code, type, weight, new RuleParameters()));

    [Fact]
    public void Correct_rules_are_accepted()
    {
        Assert.Null(Check("S01", RuleType.Hard, null, new RuleParameters(Slots: [Monday1])));
        Assert.Null(Check("S02", RuleType.Soft, 1, new RuleParameters(SubjectSlots: [new(1, [Monday1]), new(2, [Monday1])])));
        Assert.Null(Check("S04", RuleType.Hard, null, new RuleParameters(MaxLessonsPerDay: 5)));
        Assert.Null(Check("S05", RuleType.Soft, 100, new RuleParameters(SubjectIds: [2])));
        Assert.Null(Check("S06", RuleType.Soft, 100, new RuleParameters()));
    }

    [Fact]
    public void Unknown_periods_and_subjects_are_reported()
    {
        Assert.Equal(
            ("parameters.slots", "unknown"),
            Check("S01", RuleType.Hard, null, new RuleParameters(Slots: [Monday1, new RuleSlot(1, null, 1)])));
        Assert.Equal(
            ("parameters.slots", "unknown"), Check("S01", RuleType.Hard, null, new RuleParameters(Slots: [null!])));
        Assert.Equal(
            ("parameters.subjectSlots[1].subjectId", "duplicate"),
            Check("S03", RuleType.Soft, 1, new RuleParameters(SubjectSlots: [new(1, [Monday1]), new(1, [Monday2])])));
        Assert.Equal(
            ("parameters.subjectSlots[0].subjectId", "unknown"),
            Check("S03", RuleType.Soft, 1, new RuleParameters(SubjectSlots: [new(9, [Monday1])])));
        Assert.Equal(
            ("parameters.subjectSlots[0].slots", "required"),
            Check("S03", RuleType.Soft, 1, new RuleParameters(SubjectSlots: [new(1, null)])));
        Assert.Equal(
            ("parameters.subjectIds", "unknown"),
            Check("S05", RuleType.Soft, 1, new RuleParameters(SubjectIds: [1, 9])));
    }

    [Fact]
    public void Only_the_parameters_of_the_rule_are_kept_in_a_fixed_order()
    {
        var kept = SchoolRuleCatalogue.Normalize(
            Rule("S01"), new RuleParameters(Slots: [Monday2, Monday1, Monday2], SubjectIds: [1], MaxLessonsPerDay: 3));

        Assert.Equal([Monday1, Monday2], kept.Slots);
        Assert.Null(kept.SubjectIds);
        Assert.Null(kept.MaxLessonsPerDay);
    }

    private static (string Field, string Code)? Check(
        string code, RuleType type, int? weight, RuleParameters parameters) =>
        SchoolRuleCatalogue.Check(Rule(code), type, weight, parameters, Week, Subjects);

    private static SchoolRuleDefinition Rule(string code) =>
        SchoolRuleCatalogue.All.Single(rule => rule.Code == code);
}

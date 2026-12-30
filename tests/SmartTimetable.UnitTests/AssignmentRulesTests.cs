using SmartTimetable.Domain.Academic;

namespace SmartTimetable.UnitTests;

public sealed class AssignmentRulesTests
{
    [Theory]
    [InlineData(null, "required")]
    [InlineData(0, "range")]
    [InlineData(1, null)]
    [InlineData(85, "range")]
    public void Lessons_per_week_are_checked(int? lessons, string? expected) =>
        Assert.Equal(expected, AssignmentRules.CheckLessonsPerWeek(lessons));

    [Theory]
    [InlineData(null, null)]
    [InlineData(0, "range")]
    [InlineData(int.MaxValue, "range")]
    [InlineData(2, null)]
    [InlineData(3, "too_many")]
    public void Double_periods_fit_into_the_five_lessons(int? pairs, string? expected) =>
        Assert.Equal(expected, AssignmentRules.CheckDoublePeriods(pairs, 5));

    [Theory]
    [InlineData(null, 1, null)]
    [InlineData(0, null, "range")]
    [InlineData(1, null, null)]
    [InlineData(1, 1, "too_few_for_double_period")]
    [InlineData(2, 1, null)]
    [InlineData(13, null, "range")]
    public void The_daily_limit_leaves_room_for_a_double_period(int? maximum, int? pairs, string? expected) =>
        Assert.Equal(expected, AssignmentRules.CheckMaxPerDay(maximum, pairs));
}

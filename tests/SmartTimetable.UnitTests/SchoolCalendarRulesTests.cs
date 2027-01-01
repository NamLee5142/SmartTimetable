using SmartTimetable.Domain.Academic;

namespace SmartTimetable.UnitTests;

public sealed class SchoolCalendarRulesTests
{
    [Fact]
    public void A_normal_week_is_accepted_in_any_order()
    {
        Assert.Empty(SchoolCalendarRules.CheckWeek([]));
        Assert.Empty(SchoolCalendarRules.CheckWeek(
        [
            Day(6, Session.Afternoon, "13:00-13:45"),
            Day(1, Session.Afternoon, "11:30-12:15", "12:15-13:00"),
            Day(1, Session.Morning, "07:00-07:45", "07:45-08:30", "08:35-09:20", "09:25-10:10", "10:10-10:50", "10:50-11:30"),
        ]));
    }

    [Theory]
    [InlineData("07:00-07:45|07:40-08:25", "sessions[0].periods[1]", "overlap")]
    [InlineData("08:00-08:45|07:00-07:45", "sessions[0].periods[1]", "overlap")]
    [InlineData("07:45-07:45", "sessions[0].periods[0]", "before_start")]
    [InlineData("07:00:30-07:45", "sessions[0].periods[0]", "minutes")]
    [InlineData("", "sessions[0].periods", "count")]
    [InlineData("07:00-07:10|07:10-07:20|07:20-07:30|07:30-07:40|07:40-07:50|07:50-08:00|08:00-08:10", "sessions[0].periods", "count")]
    public void Wrong_periods_are_reported(string periods, string field, string code)
    {
        var week = new[] { Day(1, Session.Morning, periods.Split('|', StringSplitOptions.RemoveEmptyEntries)) };

        Assert.Equal([(field, code)], SchoolCalendarRules.CheckWeek(week));
    }

    [Fact]
    public void Wrong_sessions_are_reported()
    {
        Assert.Equal([("sessions", "required")], SchoolCalendarRules.CheckWeek(null));
        Assert.Equal(
            [
                ("sessions[1]", "duplicate"),
                ("sessions[2].dayOfWeek", "range"),
                ("sessions[3]", "required"),
                ("sessions[4]", "required"),
                ("sessions[5].periods", "count"),
                ("sessions[6].periods[0]", "required"),
            ],
            SchoolCalendarRules.CheckWeek(
            [
                Day(1, Session.Morning, "07:00-07:45"),
                Day(1, Session.Morning, "07:00-07:45"),
                Day(8, Session.Morning, "07:00-07:45"),
                null!,
                new SessionTimes(2, null, []),
                new SessionTimes(3, Session.Morning, null),
                new SessionTimes(4, Session.Morning, [new PeriodTimes(new TimeOnly(7, 0), null)]),
            ]));
    }

    [Fact]
    public void An_afternoon_cannot_start_during_the_morning()
    {
        Assert.Equal(
            [("sessions[0]", "overlap")],
            SchoolCalendarRules.CheckWeek(
            [
                Day(2, Session.Afternoon, "11:00-11:45"),
                Day(2, Session.Morning, "10:30-11:15"),
                Day(3, Session.Afternoon, "11:00-11:45"),
            ]));
    }

    [Fact]
    public void Names_and_dates_are_checked()
    {
        var day = new DateOnly(2026, 9, 5);

        Assert.Null(SchoolCalendarRules.CheckName(" 2026-2027 "));
        Assert.Equal("length", SchoolCalendarRules.CheckName(" "));
        Assert.Equal("length", SchoolCalendarRules.CheckName(new string('a', 51)));
        Assert.Equal("required", SchoolCalendarRules.CheckStart(null));
        Assert.Equal("required", SchoolCalendarRules.CheckEnd(day, null));
        Assert.Equal("before_start", SchoolCalendarRules.CheckEnd(day, day));
        Assert.Null(SchoolCalendarRules.CheckEnd(day, day.AddDays(1)));
    }

    private static SessionTimes Day(int dayOfWeek, Session session, params string[] periods) => new(
        dayOfWeek,
        session,
        [.. periods.Select(period => period.Split('-')).Select(times => new PeriodTimes(
            TimeOnly.Parse(times[0], System.Globalization.CultureInfo.InvariantCulture),
            TimeOnly.Parse(times[1], System.Globalization.CultureInfo.InvariantCulture)))]);
}

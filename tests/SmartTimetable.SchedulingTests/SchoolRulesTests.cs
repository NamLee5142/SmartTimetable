using SmartTimetable.Domain.Academic;
using SmartTimetable.Scheduling.Input;
using SmartTimetable.Scheduling.Solver;
using SmartTimetable.Scheduling.Validation;
using SmartTimetable.SchedulingTests.Data;

namespace SmartTimetable.SchedulingTests;

public class SchoolRulesTests
{
    private static readonly DaySession MondayMorning = new(1, Session.Morning);
    private static readonly DaySession MondayAfternoon = new(1, Session.Afternoon);
    private static readonly DaySession TuesdayMorning = new(2, Session.Morning);

    [Fact]
    public void Pinned_lessons_keep_their_slot()
    {
        var school = new SmallSchool(periods: 4).Assign(1, 1, lessons: 1).Assign(1, 2, lessons: 2).Pin(1, 3);

        Assert.Contains(Solve(school).Lessons, lesson => lesson is { AssignmentId: 1, SlotId: 3 });
    }

    [Fact]
    public void A_pin_outside_the_class_sessions_is_infeasible()
    {
        var school = new SmallSchool(periods: 2)
            .AddSession(MondayAfternoon, periods: 1)
            .Assign(1, 1, lessons: 1)
            .Pin(1, 3);

        AssertInfeasible(school);
    }

    [Fact]
    public void A_gap_between_lessons_is_infeasible() =>
        AssertInfeasible(new SmallSchool(periods: 5).Assign(1, 1, lessons: 2).Pin(1, 1).Pin(1, 4));

    [Fact]
    public void Other_lessons_fill_a_gap()
    {
        var school = new SmallSchool(periods: 5)
            .Assign(1, 1, lessons: 2).Assign(1, 2, lessons: 2).Pin(1, 1).Pin(1, 4);

        Assert.Equal([1, 2, 3, 4], Solve(school).Lessons.Select(lesson => lesson.SlotId).Order());
    }

    [Fact]
    public void A_session_may_start_after_the_first_period()
    {
        var school = new SmallSchool(periods: 5).Assign(1, 1, lessons: 2).Pin(1, 4).Pin(1, 5);

        Assert.Equal(SolverStatus.Optimal, Solve(school).Status);
    }

    [Fact]
    public void Free_time_between_two_sessions_is_not_a_gap()
    {
        var school = new SmallSchool(periods: 2)
            .AddSession(MondayAfternoon, periods: 2)
            .AllowSessions(1, MondayMorning, MondayAfternoon)
            .Assign(1, 1, lessons: 2)
            .Pin(1, 1)
            .Pin(1, 4);

        Assert.Equal(SolverStatus.Optimal, Solve(school).Status);
    }

    [Fact]
    public void Double_periods_are_consecutive()
    {
        var school = new SmallSchool(periods: 5)
            .Assign(1, 1, lessons: 2, doublePeriods: 1).Assign(1, 2, lessons: 1).Pin(2, 3);

        var slots = Solve(school).Lessons.Where(lesson => lesson.AssignmentId == 1).Select(lesson => lesson.SlotId);

        Assert.Contains(slots.Order().ToArray(), new long[][] { [1, 2], [4, 5] });
    }

    [Fact]
    public void A_double_period_cannot_span_two_sessions()
    {
        var school = new SmallSchool(periods: 1)
            .AddSession(MondayAfternoon, periods: 1)
            .AllowSessions(1, MondayMorning, MondayAfternoon)
            .Assign(1, 1, lessons: 2, doublePeriods: 1);

        AssertInfeasible(school);
    }

    [Fact]
    public void Three_lessons_in_a_row_are_only_one_pair()
    {
        var school = new SmallSchool(periods: 3)
            .AddSession(TuesdayMorning, periods: 1)
            .AllowSessions(1, MondayMorning, TuesdayMorning)
            .Assign(1, 1, lessons: 4, doublePeriods: 2);

        AssertInfeasible(school);
    }

    [Theory]
    [InlineData(1, SolverStatus.Infeasible)]
    [InlineData(2, SolverStatus.Optimal)]
    [InlineData(null, SolverStatus.Optimal)]
    public void Daily_limit_applies_only_when_set(int? limit, SolverStatus expected) =>
        Assert.Equal(expected, Solve(new SmallSchool(periods: 3).Assign(1, 1, lessons: 2, maxPerDay: limit)).Status);

    [Fact]
    public void Daily_limit_counts_both_sessions()
    {
        var school = new SmallSchool(periods: 1)
            .AddSession(MondayAfternoon, periods: 1)
            .AllowSessions(1, MondayMorning, MondayAfternoon)
            .Assign(1, 1, lessons: 2, maxPerDay: 1);

        AssertInfeasible(school);
    }

    [Theory]
    [InlineData(1, SolverStatus.Infeasible)]
    [InlineData(2, SolverStatus.Optimal)]
    public void Special_rooms_limit_parallel_lessons(int periods, SolverStatus expected)
    {
        var school = new SmallSchool(periods)
            .AddRoom(1)
            .AddRoom(9, typeId: 5)
            .Assign(1, 1, lessons: 1, roomNeed: RoomNeed.Special, roomType: 5)
            .Assign(2, 2, lessons: 1, roomNeed: RoomNeed.Special, roomType: 5);

        var result = Solve(school);

        Assert.Equal(expected, result.Status);
        Assert.All(result.Lessons, lesson => Assert.Equal(9, lesson.RoomId));
    }

    [Fact]
    public void Classes_sharing_a_home_room_never_use_it_together()
    {
        SmallSchool School(int periods) => new SmallSchool(periods)
            .AddRoom(1)
            .Assign(1, 1, lessons: 1, roomNeed: RoomNeed.Standard)
            .Assign(2, 2, lessons: 1, roomNeed: RoomNeed.Standard)
            .UseHomeRoom(1, 1)
            .UseHomeRoom(2, 1);

        AssertInfeasible(School(periods: 1));
        Assert.All(Solve(School(periods: 2)).Lessons, lesson => Assert.Equal(1, lesson.RoomId));
    }

    [Fact]
    public void A_missing_home_room_is_an_input_error()
    {
        var school = new SmallSchool(periods: 1)
            .AddRoom(1).Assign(1, 1, lessons: 1).Assign(2, 2, lessons: 1).UseHomeRoom(1, 1);

        Assert.Throws<ArgumentException>(() => Solve(school));
    }

    [Fact]
    public void Without_home_rooms_each_lesson_gets_a_free_room_and_classes_stay_put()
    {
        var school = new SmallSchool(periods: 3)
            .AddRoom(1).AddRoom(2)
            .Assign(1, 1, lessons: 3, roomNeed: RoomNeed.Standard)
            .Assign(2, 2, lessons: 3, roomNeed: RoomNeed.Standard);

        var lessons = Solve(school).Lessons;

        Assert.Distinct(lessons.Select(lesson => (lesson.SlotId, lesson.RoomId)));
        Assert.All(lessons.GroupBy(lesson => lesson.AssignmentId), group =>
            Assert.Single(group.Select(lesson => lesson.RoomId).Distinct()));
    }

    [Fact]
    public void Lessons_without_a_room_need_get_no_room() =>
        Assert.Null(Assert.Single(Solve(new SmallSchool(periods: 1).AddRoom(1).Assign(1, 1, lessons: 1)).Lessons).RoomId);

    [Fact]
    public void Pinned_rooms_are_respected()
    {
        var school = new SmallSchool(periods: 1)
            .AddRoom(1).AddRoom(2)
            .Assign(1, 1, lessons: 1, roomNeed: RoomNeed.Standard)
            .Assign(2, 2, lessons: 1, roomNeed: RoomNeed.Standard)
            .Pin(2, 1, roomId: 1);

        var rooms = Solve(school).Lessons.ToDictionary(lesson => lesson.AssignmentId, lesson => lesson.RoomId);

        Assert.Equal(1, rooms[2]);
        Assert.Equal(2, rooms[1]);
    }

    [Fact]
    public void Two_lessons_pinned_to_one_room_are_infeasible()
    {
        var school = new SmallSchool(periods: 1)
            .AddRoom(1).AddRoom(2)
            .Assign(1, 1, lessons: 1, roomNeed: RoomNeed.Standard)
            .Assign(2, 2, lessons: 1, roomNeed: RoomNeed.Standard)
            .Pin(1, 1, roomId: 1)
            .Pin(2, 1, roomId: 1);

        AssertInfeasible(school);
    }

    [Fact]
    public void A_pinned_room_of_the_wrong_type_is_infeasible() =>
        AssertInfeasible(new SmallSchool(periods: 1)
            .AddRoom(1).AddRoom(9, typeId: 5)
            .Assign(1, 1, lessons: 1, roomNeed: RoomNeed.Standard)
            .Pin(1, 1, roomId: 9));

    private static SolverResult Solve(SmallSchool school)
    {
        var input = school.Build();
        var result = new TimetableSolver().Solve(
            input, new SolverOptions(TimeSpan.FromSeconds(30), Workers: 2, RandomSeed: 1));
        if (result.Status == SolverStatus.Optimal)
        {
            Assert.Empty(TimetableValidator.Validate(input, result.Lessons));
        }

        return result;
    }

    private static void AssertInfeasible(SmallSchool school)
    {
        var result = Solve(school);
        Assert.Equal(SolverStatus.Infeasible, result.Status);
        Assert.Empty(result.Lessons);
    }
}

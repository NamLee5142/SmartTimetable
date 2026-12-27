using SmartTimetable.Domain.Academic;
using SmartTimetable.Scheduling.Input;
using SmartTimetable.Scheduling.Solver;
using SmartTimetable.Scheduling.Validation;
using SmartTimetable.SchedulingTests.Data;

namespace SmartTimetable.SchedulingTests;

public class TimetableSolverTests
{
    private static readonly SolverOptions Options = new(TimeSpan.FromSeconds(60), Workers: 4, RandomSeed: 1);

    [Fact]
    public void Every_lesson_is_scheduled_once()
    {
        var input = new SmallSchool(periods: 3).Assign(1, 1, lessons: 2).Assign(1, 2, lessons: 1).Build();

        var result = Solve(input);

        Assert.Equal(SolverStatus.Optimal, result.Status);
        Assert.Equal(2, result.Lessons.Count(lesson => lesson.AssignmentId == 1));
        Assert.Equal(1, result.Lessons.Count(lesson => lesson.AssignmentId == 2));
        Assert.Distinct(result.Lessons.Select(lesson => lesson.SlotId));
    }

    [Fact]
    public void A_teacher_is_never_in_two_classes_at_once()
    {
        var input = new SmallSchool(periods: 2).Assign(1, 1, lessons: 1).Assign(2, 1, lessons: 1).Build();

        var result = Solve(input);

        Assert.Equal(2, result.Lessons.Count);
        Assert.Distinct(result.Lessons.Select(lesson => lesson.SlotId));
    }

    [Fact]
    public void Two_classes_may_study_at_the_same_time_with_different_teachers()
    {
        var input = new SmallSchool(periods: 1).Assign(1, 1, lessons: 1).Assign(2, 2, lessons: 1).Build();

        Assert.Equal(2, Solve(input).Lessons.Count);
    }

    [Fact]
    public void An_overloaded_teacher_makes_the_school_infeasible()
    {
        var input = new SmallSchool(periods: 2).Assign(1, 1, lessons: 2).Assign(2, 1, lessons: 1).Build();

        AssertInfeasible(Solve(input));
    }

    [Fact]
    public void An_overloaded_class_makes_the_school_infeasible()
    {
        var input = new SmallSchool(periods: 2).Assign(1, 1, lessons: 2).Assign(1, 2, lessons: 1).Build();

        AssertInfeasible(Solve(input));
    }

    [Fact]
    public void Classes_study_only_in_their_allowed_sessions()
    {
        var afternoon = new DaySession(1, Session.Afternoon);
        var input = new SmallSchool(periods: 3)
            .AddSession(afternoon, periods: 2)
            .AllowSessions(1, afternoon)
            .Assign(1, 1, lessons: 2)
            .Build();

        var used = Solve(input).Lessons.Select(lesson => input.Slots.Single(slot => slot.Id == lesson.SlotId));

        Assert.Equal([afternoon, afternoon], used.Select(slot => slot.DaySession));
    }

    [Fact]
    public void Running_out_of_time_is_reported_as_unknown()
    {
        var input = SchoolGenerator.Create(classCount: 20, seed: 1);

        var result = Solve(input, Options with { TimeLimit = TimeSpan.Zero });

        Assert.Equal(SolverStatus.Unknown, result.Status);
        Assert.Empty(result.Lessons);
    }

    [Fact]
    public void A_cancelled_run_gives_no_result() =>
        Assert.Throws<OperationCanceledException>(() => new TimetableSolver().Solve(
            new SmallSchool(periods: 1).Assign(1, 1, lessons: 1).Build(), Options, new CancellationToken(true)));

    [Theory]
    [InlineData(20)]
    [InlineData(40)]
    [InlineData(80)]
    public void A_generated_school_gets_a_timetable_without_clashes(int classCount)
    {
        var input = SchoolGenerator.Create(classCount, seed: 1);
        var assignments = input.Assignments.ToDictionary(item => item.Id);

        var result = Solve(input);

        Assert.Equal(SolverStatus.Optimal, result.Status);
        Assert.All(input.Assignments, item => Assert.Equal(
            item.LessonsPerWeek, result.Lessons.Count(lesson => lesson.AssignmentId == item.Id)));
        Assert.Distinct(result.Lessons.Select(item => (item.SlotId, assignments[item.AssignmentId].ClassId)));
        Assert.Distinct(result.Lessons.Select(item => (item.SlotId, assignments[item.AssignmentId].TeacherId)));
        Assert.Distinct(result.Lessons.Where(item => item.RoomId is not null).Select(item => (item.SlotId, item.RoomId)));
        Assert.All(input.PinnedLessons, pin => Assert.Contains(
            result.Lessons, item => item.AssignmentId == pin.AssignmentId && item.SlotId == pin.SlotId));
        Assert.Empty(TimetableValidator.Validate(input, result.Lessons));
    }

    private static SolverResult Solve(SchedulingInput input, SolverOptions? options = null) =>
        new TimetableSolver().Solve(input, options ?? Options);

    private static void AssertInfeasible(SolverResult result)
    {
        Assert.Equal(SolverStatus.Infeasible, result.Status);
        Assert.Empty(result.Lessons);
    }
}

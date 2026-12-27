using SmartTimetable.Domain.Academic;
using SmartTimetable.Scheduling.Input;
using SmartTimetable.Scheduling.Solver;
using SmartTimetable.Scheduling.Validation;
using SmartTimetable.SchedulingTests.Data;

namespace SmartTimetable.SchedulingTests;

/// <summary>The solver and the validator are written separately and must agree with each other.</summary>
public class SolverAndValidatorTests
{
    private const long SpecialRoom = 9;

    [Fact]
    public void Damage_to_a_solved_timetable_is_always_found()
    {
        var input = SchoolGenerator.Create(classCount: 20, seed: 2);
        var lessons = Solve(input).Lessons;
        var assignments = input.Assignments.ToDictionary(item => item.Id);
        Assert.NotEmpty(lessons);
        Assert.Empty(TimetableValidator.Validate(input, lessons));

        for (var index = 0; index < lessons.Count; index++)
        {
            var lesson = lessons[index];
            var others = lessons.Where((_, other) => other != index).ToArray();
            var classId = assignments[lesson.AssignmentId].ClassId;
            var busy = others.First(other => assignments[other.AssignmentId].ClassId == classId);

            AssertFound(HardRule.WrongLessonCount, others);
            AssertFound(HardRule.WrongLessonCount, [.. lessons, lesson]);
            AssertFound(HardRule.ClassClash, [.. others, lesson with { SlotId = busy.SlotId }]);
            AssertFound(HardRule.UnsuitableRoom, [.. others, lesson with { RoomId = -1 }]);
        }

        void AssertFound(HardRule rule, IReadOnlyList<ScheduledLesson> damaged) =>
            Assert.Contains(TimetableValidator.Validate(input, damaged), item => item.Rule == rule);
    }

    /// <summary>Tries every possible timetable of tiny random schools and compares with the solver.</summary>
    [Fact]
    public void The_solver_finds_a_timetable_exactly_when_a_valid_one_exists()
    {
        var random = new Random(1);
        var feasible = 0;
        const int schools = 60;

        for (var number = 0; number < schools; number++)
        {
            var input = CreateTinySchool(random);
            var exists = AllTimetables(input).Any(lessons => TimetableValidator.Validate(input, lessons).Count == 0);

            var result = Solve(input);

            Assert.Equal(exists ? SolverStatus.Optimal : SolverStatus.Infeasible, result.Status);
            if (exists)
            {
                feasible++;
                Assert.Empty(TimetableValidator.Validate(input, result.Lessons));
            }
        }

        // Both answers must be common, otherwise the comparison proves little
        Assert.InRange(feasible, schools / 5, schools * 4 / 5);
    }

    private static SchedulingInput CreateTinySchool(Random random)
    {
        var morning = new DaySession(1, Session.Morning);
        var afternoon = new DaySession(1, Session.Afternoon);
        var school = new SmallSchool(periods: 3)
            .AddSession(afternoon, periods: 3)
            .AddRoom(SpecialRoom, typeId: 5);
        DaySession[][] choices = [[morning], [afternoon], [morning, afternoon]];
        school.AllowSessions(1, choices[random.Next(3)]).AllowSessions(2, choices[random.Next(3)]);

        // The need of a subject is the same in every class
        var needs = new[] { RandomNeed(), RandomNeed() };
        foreach (var (classId, teacherId) in new[] { (1, 1), (1, 2), (2, random.Next(1, 3)) })
        {
            var lessons = random.Next(1, 4);
            var need = needs[teacherId - 1];
            school.Assign(
                classId,
                teacherId,
                lessons,
                doublePeriods: lessons > 1 && random.Next(3) == 0 ? 1 : null,
                maxPerDay: random.Next(4) == 0 ? 2 : null,
                need,
                need == RoomNeed.Special ? 5 : null);
        }

        if (random.Next(2) == 0)
        {
            school.Pin(random.Next(1, 4), random.Next(1, 7));
        }

        return school.Build();

        RoomNeed RandomNeed() => random.Next(2) == 0 ? RoomNeed.Special : RoomNeed.None;
    }

    private static IEnumerable<ScheduledLesson[]> AllTimetables(SchedulingInput input)
    {
        var subjects = input.Subjects.ToDictionary(item => item.Id);
        IEnumerable<ScheduledLesson[]> timetables = [[]];
        foreach (var assignment in input.Assignments)
        {
            long? room = subjects[assignment.SubjectId].RoomNeed == RoomNeed.Special ? SpecialRoom : null;
            var options = Enumerable.Range(0, 1 << input.Slots.Count)
                .Select(chosen => input.Slots
                    .Where((_, index) => (chosen & (1 << index)) != 0)
                    .Select(slot => new ScheduledLesson(assignment.Id, slot.Id, room))
                    .ToArray())
                .Where(lessons => lessons.Length == assignment.LessonsPerWeek)
                .ToArray();
            timetables = timetables.SelectMany(_ => options, (start, option) => start.Concat(option).ToArray());
        }

        return timetables;
    }

    private static SolverResult Solve(SchedulingInput input) => new TimetableSolver().Solve(
        input, new SolverOptions(TimeSpan.FromSeconds(60), Workers: 2, RandomSeed: 1));
}

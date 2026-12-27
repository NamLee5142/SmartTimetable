using Google.OrTools.Sat;
using SmartTimetable.Scheduling.Input;

namespace SmartTimetable.Scheduling.Solver;

/// <summary>
/// The timetable as a constraint model. One yes/no variable says whether an assignment
/// has a lesson in a slot. Variables exist only for the allowed sessions of the class.
/// </summary>
internal sealed class TimetableModel
{
    private readonly List<Placement> _placements = [];

    public TimetableModel(SchedulingInput input)
    {
        CreatePlacements(input);
        RequireLessonCounts(input);
        PreventClashes(placement => placement.Assignment.ClassId);
        PreventClashes(placement => placement.Assignment.TeacherId);
    }

    public CpModel Model { get; } = new();

    public IReadOnlyList<ScheduledLesson> ReadLessons(CpSolver solver) =>
    [
        .. _placements
            .Where(placement => solver.BooleanValue(placement.IsUsed))
            .Select(placement => new ScheduledLesson(placement.Assignment.Id, placement.Slot.Id)),
    ];

    private void CreatePlacements(SchedulingInput input)
    {
        var classes = input.Classes.ToDictionary(item => item.Id);
        var slotsOfSession = input.Slots.ToLookup(slot => slot.DaySession);

        foreach (var assignment in input.Assignments)
        {
            foreach (var slot in classes[assignment.ClassId].AllowedSessions.SelectMany(item => slotsOfSession[item]))
            {
                var isUsed = Model.NewBoolVar($"a{assignment.Id}_s{slot.Id}");
                _placements.Add(new Placement(assignment, slot, isUsed));
            }
        }
    }

    /// <summary>Rule H09: exactly the required number of lessons per week.</summary>
    private void RequireLessonCounts(SchedulingInput input)
    {
        var placements = _placements.ToLookup(placement => placement.Assignment.Id, placement => placement.IsUsed);
        foreach (var assignment in input.Assignments)
        {
            Model.Add(LinearExpr.Sum(placements[assignment.Id]) == assignment.LessonsPerWeek);
        }
    }

    /// <summary>Rules H01 and H02: a teacher or class has at most one lesson in a slot.</summary>
    private void PreventClashes(Func<Placement, long> owner)
    {
        foreach (var group in _placements.GroupBy(placement => (owner(placement), placement.Slot.Id)))
        {
            Model.AddAtMostOne(group.Select(placement => placement.IsUsed));
        }
    }

    private sealed record Placement(AssignmentInput Assignment, SlotInput Slot, BoolVar IsUsed);
}

using Google.OrTools.Sat;
using SmartTimetable.Scheduling.Input;

namespace SmartTimetable.Scheduling.Solver;

/// <summary>
/// The timetable as a constraint model. One yes/no variable says whether an assignment
/// has a lesson in a slot. Variables exist only for the allowed sessions of the class,
/// which covers rules H04 and H05. The rule codes refer to the scheduling rules catalogue.
/// </summary>
internal sealed class TimetableModel
{
    private readonly SchedulingInput _input;
    private readonly List<Placement> _placements = [];
    private readonly ILookup<long, Placement> _placementsOfAssignment;
    private readonly RoomPlan _rooms;

    public TimetableModel(SchedulingInput input)
    {
        _input = input;
        CreatePlacements();
        _placementsOfAssignment = _placements.ToLookup(placement => placement.Assignment.Id);
        _rooms = new RoomPlan(input);

        RequireLessonCounts();
        PreventClashes(placement => placement.Assignment.ClassId);
        PreventClashes(placement => placement.Assignment.TeacherId);
        KeepPinnedLessons();
        PreventGaps();
        RequireDoublePeriods();
        LimitLessonsPerDay();
        _rooms.AddRules(Model, _placements);
    }

    public CpModel Model { get; } = new();

    public IReadOnlyList<ScheduledLesson> ReadLessons(CpSolver solver) =>
        _rooms.AssignRooms([.. _placements.Where(placement => solver.BooleanValue(placement.IsUsed))]);

    private void CreatePlacements()
    {
        var classes = _input.Classes.ToDictionary(item => item.Id);
        var slotsOfSession = _input.Slots.ToLookup(slot => slot.DaySession);

        foreach (var assignment in _input.Assignments)
        {
            foreach (var slot in classes[assignment.ClassId].AllowedSessions.SelectMany(item => slotsOfSession[item]))
            {
                var isUsed = Model.NewBoolVar($"a{assignment.Id}_s{slot.Id}");
                _placements.Add(new Placement(assignment, slot, isUsed));
            }
        }
    }

    /// <summary>H09: exactly the required number of lessons per week.</summary>
    private void RequireLessonCounts()
    {
        foreach (var assignment in _input.Assignments)
        {
            Model.Add(Count(_placementsOfAssignment[assignment.Id]) == assignment.LessonsPerWeek);
        }
    }

    /// <summary>H01 and H02: a teacher or class has at most one lesson in a slot.</summary>
    private void PreventClashes(Func<Placement, long> owner)
    {
        foreach (var group in _placements.GroupBy(placement => (owner(placement), placement.Slot.Id)))
        {
            Model.AddAtMostOne(group.Select(placement => placement.IsUsed));
        }
    }

    /// <summary>H06: pinned lessons stay in their slot.</summary>
    private void KeepPinnedLessons()
    {
        foreach (var pin in _input.PinnedLessons)
        {
            var placement = _placementsOfAssignment[pin.AssignmentId]
                .SingleOrDefault(placement => placement.Slot.Id == pin.SlotId);
            if (placement is null)
            {
                // The slot is outside the sessions of the class, so the pin can never be respected
                Model.AddImpossible();
            }
            else
            {
                Model.Add(placement.IsUsed == 1);
            }
        }
    }

    /// <summary>H10: inside a session, a class has no empty period between two lessons.</summary>
    private void PreventGaps()
    {
        foreach (var session in _placements.GroupBy(
            placement => (placement.Assignment.ClassId, placement.Slot.DaySession)))
        {
            // PreventClashes makes each of these sums 0 or 1
            var hasLesson = session
                .GroupBy(placement => placement.Slot.PeriodIndex)
                .OrderBy(period => period.Key)
                .Select(period => Count(period))
                .ToArray();

            for (var first = 0; first < hasLesson.Length; first++)
            {
                for (var last = first + 2; last < hasLesson.Length; last++)
                {
                    for (var between = first + 1; between < last; between++)
                    {
                        Model.Add(hasLesson[first] + hasLesson[last] - hasLesson[between] <= 1);
                    }
                }
            }
        }
    }

    /// <summary>H11: enough pairs of consecutive lessons. A lesson belongs to at most one pair.</summary>
    private void RequireDoublePeriods()
    {
        foreach (var assignment in _input.Assignments.Where(item => item.DoublePeriodCount > 0))
        {
            var pairs = new List<BoolVar>();
            foreach (var session in _placementsOfAssignment[assignment.Id]
                .GroupBy(placement => placement.Slot.DaySession))
            {
                var periods = session.OrderBy(placement => placement.Slot.PeriodIndex).ToArray();
                BoolVar? previousPair = null;
                for (var index = 1; index < periods.Length; index++)
                {
                    if (periods[index].Slot.PeriodIndex != periods[index - 1].Slot.PeriodIndex + 1)
                    {
                        previousPair = null;
                        continue;
                    }

                    var pair = Model.NewBoolVar($"a{assignment.Id}_pair{periods[index].Slot.Id}");
                    Model.AddImplication(pair, periods[index - 1].IsUsed);
                    Model.AddImplication(pair, periods[index].IsUsed);
                    if (previousPair is not null)
                    {
                        Model.AddAtMostOne([previousPair, pair]);
                    }

                    pairs.Add(pair);
                    previousPair = pair;
                }
            }

            Model.Add(LinearExpr.Sum(pairs) >= assignment.DoublePeriodCount!.Value);
        }
    }

    /// <summary>H12: not too many lessons of one assignment on the same day.</summary>
    private void LimitLessonsPerDay()
    {
        foreach (var assignment in _input.Assignments)
        {
            if (assignment.MaxLessonsPerDay is not { } limit)
            {
                continue;
            }

            foreach (var day in _placementsOfAssignment[assignment.Id]
                .GroupBy(placement => placement.Slot.DaySession.DayOfWeek))
            {
                Model.Add(Count(day) <= limit);
            }
        }
    }

    private static LinearExpr Count(IEnumerable<Placement> placements) =>
        LinearExpr.Sum(placements.Select(placement => placement.IsUsed));
}

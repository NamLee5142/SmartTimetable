using Google.OrTools.Sat;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Scheduling.Input;

namespace SmartTimetable.Scheduling.Solver;

/// <summary>
/// H03 and H08: every lesson gets a suitable room and no room is used twice at once.
/// Rooms of one type are interchangeable, so the solver only limits how many are used in a slot.
/// Concrete rooms are chosen afterwards, which always works and keeps the model small.
/// </summary>
internal sealed class RoomPlan
{
    private readonly Dictionary<long, SubjectInput> _subjects;
    private readonly Dictionary<long, ClassInput> _classes;
    private readonly Dictionary<(long AssignmentId, long SlotId), long> _pinnedRooms;
    private readonly ILookup<RoomPool, long> _roomsOfPool;
    private readonly bool _fixedRooms;

    public RoomPlan(SchedulingInput input)
    {
        _fixedRooms = input.ClassesHaveFixedRooms;
        _subjects = input.Subjects.ToDictionary(item => item.Id);
        _classes = input.Classes.ToDictionary(item => item.Id);
        _roomsOfPool = input.Rooms.ToLookup(room => new RoomPool(room.RoomTypeId), room => room.Id);
        _pinnedRooms = input.PinnedLessons
            .Where(pin => pin.RoomId is not null)
            .ToDictionary(pin => (pin.AssignmentId, pin.SlotId), pin => pin.RoomId!.Value);

        if (_fixedRooms)
        {
            var standardRooms = _roomsOfPool[RoomPool.Standard].ToHashSet();
            var wrong = input.Classes.FirstOrDefault(
                item => item.HomeRoomId is not { } room || !standardRooms.Contains(room));
            if (wrong is not null)
            {
                throw new ArgumentException($"Class {wrong.Id} needs a standard home room.", nameof(input));
            }
        }
    }

    public void AddRules(CpModel model, IReadOnlyList<Placement> placements)
    {
        foreach (var group in placements
            .Where(placement => HomeRoom(placement.Assignment) is not null)
            .GroupBy(placement => (HomeRoom(placement.Assignment), placement.Slot.Id)))
        {
            model.AddAtMostOne(group.Select(placement => placement.IsUsed));
        }

        foreach (var group in placements
            .Where(placement => Pool(placement.Assignment) is not null)
            .GroupBy(placement => (Pool: Pool(placement.Assignment)!.Value, placement.Slot.Id)))
        {
            model.Add(LinearExpr.Sum(group.Select(placement => placement.IsUsed))
                <= _roomsOfPool[group.Key.Pool].Count());
        }

        if (!PinnedRoomsArePossible(placements))
        {
            model.AddImpossible();
        }
    }

    public IReadOnlyList<ScheduledLesson> AssignRooms(IReadOnlyList<Placement> lessons)
    {
        var result = new List<ScheduledLesson>();
        var lastRoomOfClass = new Dictionary<long, long>();

        foreach (var slot in lessons
            .GroupBy(lesson => lesson.Slot)
            .OrderBy(slot => slot.Key.DaySession.DayOfWeek)
            .ThenBy(slot => slot.Key.DaySession.Session)
            .ThenBy(slot => slot.Key.PeriodIndex))
        {
            var used = slot
                .Where(lesson => PinnedRoom(lesson) is not null)
                .Select(lesson => PinnedRoom(lesson)!.Value)
                .ToHashSet();

            // Classes that can stay in their previous room choose first
            foreach (var lesson in slot.OrderBy(lesson => CanStay(lesson, used) ? 0 : 1))
            {
                var classId = lesson.Assignment.ClassId;
                var room = PinnedRoom(lesson) ?? HomeRoom(lesson.Assignment);
                if (room is null && Pool(lesson.Assignment) is { } pool)
                {
                    room = CanStay(lesson, used)
                        ? lastRoomOfClass[classId]
                        : _roomsOfPool[pool].First(candidate => !used.Contains(candidate));
                    used.Add(room.Value);
                    if (pool == RoomPool.Standard)
                    {
                        lastRoomOfClass[classId] = room.Value;
                    }
                }

                result.Add(new ScheduledLesson(lesson.Assignment.Id, lesson.Slot.Id, room));
            }
        }

        return result;

        bool CanStay(Placement lesson, HashSet<long> used) =>
            Pool(lesson.Assignment) == RoomPool.Standard
            && lastRoomOfClass.TryGetValue(lesson.Assignment.ClassId, out var room)
            && !used.Contains(room);
    }

    private bool PinnedRoomsArePossible(IReadOnlyList<Placement> placements)
    {
        var pinned = placements.Where(placement => PinnedRoom(placement) is not null).ToList();
        return pinned.All(placement => IsSuitable(placement.Assignment, PinnedRoom(placement)!.Value))
            && pinned.DistinctBy(placement => (placement.Slot.Id, PinnedRoom(placement))).Count() == pinned.Count;
    }

    private bool IsSuitable(AssignmentInput assignment, long room) =>
        HomeRoom(assignment) == room
        || (Pool(assignment) is { } pool && _roomsOfPool[pool].Contains(room));

    private long? PinnedRoom(Placement placement) =>
        _pinnedRooms.TryGetValue((placement.Assignment.Id, placement.Slot.Id), out var room) ? room : null;

    /// <summary>The fixed room of the class, when lessons of this assignment take place there.</summary>
    private long? HomeRoom(AssignmentInput assignment) =>
        _fixedRooms && _subjects[assignment.SubjectId].RoomNeed == RoomNeed.Standard
            ? _classes[assignment.ClassId].HomeRoomId
            : null;

    /// <summary>The group of rooms to choose from, or nothing when no choice is needed.</summary>
    private RoomPool? Pool(AssignmentInput assignment)
    {
        var subject = _subjects[assignment.SubjectId];
        return subject.RoomNeed switch
        {
            RoomNeed.Special => new RoomPool(subject.RoomTypeId),
            RoomNeed.Standard when !_fixedRooms => RoomPool.Standard,
            _ => null,
        };
    }

    private readonly record struct RoomPool(long? RoomTypeId)
    {
        public static RoomPool Standard => new(null);
    }
}

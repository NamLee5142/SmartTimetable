using SmartTimetable.Domain.Academic;
using SmartTimetable.Scheduling.Input;

namespace SmartTimetable.SchedulingTests.Data;

/// <summary>Builds tiny schools whose correct result can be checked by hand.</summary>
internal sealed class SmallSchool
{
    private static readonly DaySession MondayMorning = new(1, Session.Morning);

    private readonly List<SlotInput> _slots = [];
    private readonly Dictionary<long, ClassInput> _classes = [];
    private readonly Dictionary<long, TeacherInput> _teachers = [];
    private readonly Dictionary<long, SubjectInput> _subjects = [];
    private readonly List<AssignmentInput> _assignments = [];
    private readonly List<RoomInput> _rooms = [];
    private readonly List<PinnedLessonInput> _pins = [];
    private bool _fixedRooms;

    /// <param name="periods">Number of periods on Monday morning.</param>
    public SmallSchool(int periods) => AddSession(MondayMorning, periods);

    public SmallSchool AddSession(DaySession daySession, int periods)
    {
        for (var period = 1; period <= periods; period++)
        {
            _slots.Add(new SlotInput(_slots.Count + 1, daySession, period));
        }

        return this;
    }

    public SmallSchool AllowSessions(long classId, params DaySession[] sessions)
    {
        _classes[classId] = new ClassInput(classId, $"C{classId}", 0, null, sessions);
        return this;
    }

    public SmallSchool AddRoom(long roomId, long? typeId = null)
    {
        _rooms.Add(new RoomInput(roomId, $"R{roomId}", typeId));
        return this;
    }

    /// <summary>Call after the classes have their assignments.</summary>
    public SmallSchool UseHomeRoom(long classId, long roomId)
    {
        _fixedRooms = true;
        _classes[classId] = _classes[classId] with { HomeRoomId = roomId };
        return this;
    }

    /// <summary>Assignments and slots are numbered from 1 in the order they were added.</summary>
    public SmallSchool Pin(long assignmentId, long slotId, long? roomId = null)
    {
        _pins.Add(new PinnedLessonInput(assignmentId, slotId, roomId));
        return this;
    }

    /// <summary>Teacher N teaches subject N. Classes study on Monday morning unless told otherwise.</summary>
    public SmallSchool Assign(
        long classId,
        long teacherId,
        int lessons,
        int? doublePeriods = null,
        int? maxPerDay = null,
        RoomNeed roomNeed = RoomNeed.None,
        long? roomType = null)
    {
        if (!_classes.ContainsKey(classId))
        {
            AllowSessions(classId, MondayMorning);
        }

        _subjects[teacherId] = new SubjectInput(
            teacherId, $"S{teacherId}", SubjectKind.Academic, roomNeed, roomType);
        _teachers[teacherId] = new TeacherInput(teacherId, $"T{teacherId}", teacherId);
        _assignments.Add(new AssignmentInput(
            _assignments.Count + 1, classId, teacherId, teacherId, lessons, doublePeriods, maxPerDay));
        return this;
    }

    public SchedulingInput Build() => new(
        _fixedRooms,
        _slots,
        _rooms,
        [.. _subjects.Values],
        [.. _teachers.Values],
        [.. _classes.Values],
        _assignments,
        _pins);
}

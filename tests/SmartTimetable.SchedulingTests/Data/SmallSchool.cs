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

    /// <summary>Teacher N teaches subject N. Classes study on Monday morning unless told otherwise.</summary>
    public SmallSchool Assign(long classId, long teacherId, int lessons)
    {
        if (!_classes.ContainsKey(classId))
        {
            AllowSessions(classId, MondayMorning);
        }

        _subjects[teacherId] = new SubjectInput(
            teacherId, $"S{teacherId}", SubjectKind.Academic, RoomNeed.None, null);
        _teachers[teacherId] = new TeacherInput(teacherId, $"T{teacherId}", teacherId);
        _assignments.Add(new AssignmentInput(
            _assignments.Count + 1, classId, teacherId, teacherId, lessons, null, null));
        return this;
    }

    public SchedulingInput Build() => new(
        ClassesHaveFixedRooms: false,
        _slots,
        [],
        [.. _subjects.Values],
        [.. _teachers.Values],
        [.. _classes.Values],
        _assignments,
        []);
}

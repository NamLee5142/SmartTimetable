namespace SmartTimetable.Domain.Academic;

/// <summary>
/// Finds pinned lessons that cannot take place. It runs before a lesson is pinned and again for the list,
/// because later changes of teachers, lessons or class settings can break a pin.
/// </summary>
/// <param name="semester">With its sessions and periods.</param>
public sealed class PinnedLessonCheck(Semester semester, IEnumerable<Room> rooms)
{
    private readonly Dictionary<long, TeachingSession> _sessions = semester.Sessions
        .SelectMany(session => session.Slots, (session, slot) => (session, slot))
        .ToDictionary(item => item.slot.Id, item => item.session);

    private readonly Dictionary<long, Room> _rooms = rooms.ToDictionary(room => room.Id);

    public bool HasSlot(long timeSlotId) => _sessions.ContainsKey(timeSlotId);

    /// <param name="lesson">Its assignment is loaded with the subject and the class settings.</param>
    /// <param name="all">All pinned lessons of the semester. It may contain the lesson itself.</param>
    /// <returns>The field and code of the first problem, or nothing.</returns>
    public (string Field, string Code)? FindProblem(PinnedLesson lesson, IEnumerable<PinnedLesson> all)
    {
        var assignment = lesson.TeachingAssignment;
        var session = _sessions[lesson.TimeSlotId];
        var others = all.Where(other => other != lesson).ToList();
        var ofAssignment = others.Where(other => other.TeachingAssignment.Id == assignment.Id).ToList();
        var atSameTime = others.Where(other => other.TimeSlotId == lesson.TimeSlotId).ToList();
        var onSameDay = ofAssignment.Count(other => _sessions[other.TimeSlotId].DayOfWeek == session.DayOfWeek);

        string? slotProblem =
            assignment.ClassSemester.AllowedSessions.All(allowed => allowed.Id != session.Id) ? "class_not_in_session"
            : atSameTime.Any(other => other.TeachingAssignment.Id == assignment.Id) ? "already_pinned"
            : atSameTime.Any(other =>
                other.TeachingAssignment.ClassSemesterId == assignment.ClassSemesterId) ? "class_busy"
            : atSameTime.Any(other => other.TeachingAssignment.TeacherId == assignment.TeacherId) ? "teacher_busy"
            : ofAssignment.Count >= assignment.LessonsPerWeek ? "all_lessons_pinned"
            : onSameDay >= assignment.MaxLessonsPerDay ? "daily_limit"
            : null;
        if (slotProblem is not null)
        {
            return ("timeSlotId", slotProblem);
        }

        if (lesson.RoomId is not { } roomId)
        {
            return null;
        }

        return !_rooms.TryGetValue(roomId, out var room) || !room.IsActive ? ("roomId", "unknown")
            : !IsSuitable(room, assignment) ? ("roomId", "unsuitable")
            : atSameTime.Any(other => other.RoomId == roomId) ? ("roomId", "room_busy")
            : null;
    }

    private bool IsSuitable(Room room, TeachingAssignment assignment) => assignment.Subject!.RoomNeed switch
    {
        RoomNeed.Special => room.RoomTypeId == assignment.Subject.RoomTypeId,
        RoomNeed.Standard => semester.ClassesHaveFixedRoom == true
            ? room.Id == assignment.ClassSemester.HomeRoomId
            : room.RoomTypeId is null,
        _ => false,
    };
}

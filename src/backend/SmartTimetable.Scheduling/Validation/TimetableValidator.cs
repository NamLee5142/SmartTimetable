using SmartTimetable.Domain.Academic;
using SmartTimetable.Scheduling.Input;
using SmartTimetable.Scheduling.Solver;

namespace SmartTimetable.Scheduling.Validation;

/// <summary>
/// Checks a finished or hand-edited timetable against every mandatory rule.
/// It deliberately shares no rule code with the solver, so a mistake in one is caught by the other.
/// </summary>
public static class TimetableValidator
{
    /// <returns>Every violation found. Empty when the timetable is valid.</returns>
    public static IReadOnlyList<Violation> Validate(
        SchedulingInput input, IReadOnlyList<ScheduledLesson> lessons)
    {
        var slots = input.Slots.ToDictionary(slot => slot.Id);
        var assignments = input.Assignments.ToDictionary(assignment => assignment.Id);
        var classes = input.Classes.ToDictionary(item => item.Id);
        var subjects = input.Subjects.ToDictionary(subject => subject.Id);
        var teachers = input.Teachers.ToDictionary(teacher => teacher.Id);
        var rooms = input.Rooms.ToDictionary(room => room.Id);

        var violations = new List<Violation>();
        var placed = new List<PlacedLesson>();
        foreach (var lesson in lessons)
        {
            var slot = slots.GetValueOrDefault(lesson.SlotId);
            if (slot is null)
            {
                violations.Add(new Violation(HardRule.UnknownSlot, [lesson], lesson.AssignmentId));
            }

            var assignment = assignments.GetValueOrDefault(lesson.AssignmentId);
            var schoolClass = assignment is null ? null : classes.GetValueOrDefault(assignment.ClassId);
            var subject = assignment is null ? null : subjects.GetValueOrDefault(assignment.SubjectId);
            var teacher = assignment is null ? null : teachers.GetValueOrDefault(assignment.TeacherId);
            if (assignment is null || schoolClass is null || subject is null || teacher is null)
            {
                violations.Add(new Violation(HardRule.InvalidAssignment, [lesson], lesson.AssignmentId));
                continue;
            }

            if (subject.Kind == SubjectKind.Academic && teacher.SubjectId != subject.Id)
            {
                violations.Add(new Violation(HardRule.InvalidAssignment, [lesson], lesson.AssignmentId));
            }

            if (!IsRoomSuitable(lesson.RoomId, subject, schoolClass))
            {
                violations.Add(new Violation(HardRule.UnsuitableRoom, [lesson], lesson.AssignmentId));
            }

            if (slot is null)
            {
                continue;
            }

            if (!schoolClass.AllowedSessions.Contains(slot.DaySession))
            {
                violations.Add(new Violation(HardRule.SessionNotAllowed, [lesson], lesson.AssignmentId));
            }

            placed.Add(new PlacedLesson(lesson, assignment, slot));
        }

        FindClashes(HardRule.TeacherClash, item => item.Assignment.TeacherId);
        FindClashes(HardRule.ClassClash, item => item.Assignment.ClassId);
        FindClashes(HardRule.RoomClash, item => item.Lesson.RoomId);
        FindMovedPins();
        FindGaps();

        var placedByAssignment = placed.ToLookup(item => item.Assignment.Id);
        var lessonsByAssignment = lessons.ToLookup(lesson => lesson.AssignmentId);
        foreach (var assignment in input.Assignments)
        {
            CheckAssignment(assignment, [.. placedByAssignment[assignment.Id]]);
        }

        return violations;

        bool IsRoomSuitable(long? roomId, SubjectInput subject, ClassInput schoolClass)
        {
            if (subject.RoomNeed == RoomNeed.None)
            {
                return roomId is null;
            }

            if (roomId is null || !rooms.TryGetValue(roomId.Value, out var room))
            {
                return false;
            }

            if (subject.RoomNeed == RoomNeed.Special)
            {
                return room.RoomTypeId is not null && room.RoomTypeId == subject.RoomTypeId;
            }

            return room.RoomTypeId is null
                && (!input.ClassesHaveFixedRooms || room.Id == schoolClass.HomeRoomId);
        }

        void FindClashes(HardRule rule, Func<PlacedLesson, long?> owner)
        {
            foreach (var clash in placed
                .Where(item => owner(item) is not null)
                .GroupBy(item => (owner(item), item.Slot.Id))
                .Where(group => group.Count() > 1))
            {
                violations.Add(new Violation(rule, LessonsOf(clash)));
            }
        }

        void FindMovedPins()
        {
            var byPlace = lessons.ToLookup(lesson => (lesson.AssignmentId, lesson.SlotId));
            foreach (var pin in input.PinnedLessons)
            {
                if (!byPlace[(pin.AssignmentId, pin.SlotId)]
                    .Any(lesson => pin.RoomId is null || lesson.RoomId == pin.RoomId))
                {
                    violations.Add(new Violation(HardRule.PinnedLessonMoved, [], pin.AssignmentId));
                }
            }
        }

        void FindGaps()
        {
            var slotsOfSession = input.Slots.ToLookup(slot => slot.DaySession);
            foreach (var session in placed.GroupBy(item => (item.Assignment.ClassId, item.Slot.DaySession)))
            {
                var used = session.Select(item => item.Slot.PeriodIndex).ToHashSet();
                if (slotsOfSession[session.Key.DaySession].Any(slot =>
                    slot.PeriodIndex > used.Min()
                    && slot.PeriodIndex < used.Max()
                    && !used.Contains(slot.PeriodIndex)))
                {
                    violations.Add(new Violation(HardRule.GapInSession, LessonsOf(session)));
                }
            }
        }

        void CheckAssignment(AssignmentInput assignment, PlacedLesson[] own)
        {
            var all = lessonsByAssignment[assignment.Id].ToArray();
            if (all.Length != assignment.LessonsPerWeek)
            {
                violations.Add(new Violation(HardRule.WrongLessonCount, all, assignment.Id));
            }

            if (assignment.DoublePeriodCount is { } required && CountPairs(own) < required)
            {
                violations.Add(new Violation(HardRule.MissingDoublePeriod, LessonsOf(own), assignment.Id));
            }

            if (assignment.MaxLessonsPerDay is { } limit)
            {
                foreach (var day in own
                    .GroupBy(item => item.Slot.DaySession.DayOfWeek)
                    .Where(day => day.Count() > limit))
                {
                    violations.Add(new Violation(
                        HardRule.TooManyLessonsPerDay, LessonsOf(day), assignment.Id));
                }
            }
        }
    }

    /// <summary>Walks through each session in order. A lesson that joins a pair cannot join another.</summary>
    private static int CountPairs(IEnumerable<PlacedLesson> lessons)
    {
        var pairs = 0;
        foreach (var session in lessons.GroupBy(item => item.Slot.DaySession))
        {
            int? waiting = null;
            foreach (var period in session.Select(item => item.Slot.PeriodIndex).Distinct().Order())
            {
                if (waiting == period - 1)
                {
                    pairs++;
                    waiting = null;
                }
                else
                {
                    waiting = period;
                }
            }
        }

        return pairs;
    }

    private static ScheduledLesson[] LessonsOf(IEnumerable<PlacedLesson> items) =>
        [.. items.Select(item => item.Lesson)];

    private sealed record PlacedLesson(ScheduledLesson Lesson, AssignmentInput Assignment, SlotInput Slot);
}

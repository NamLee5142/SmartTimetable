using SmartTimetable.Domain.Academic;
using SmartTimetable.Scheduling.Input;
using SmartTimetable.Scheduling.Solver;
using SmartTimetable.Scheduling.Validation;
using SmartTimetable.SchedulingTests.Data;

namespace SmartTimetable.SchedulingTests;

/// <summary>The timetables here are written by hand, so these tests do not depend on the solver.</summary>
public class TimetableValidatorTests
{
    private static readonly DaySession MondayMorning = new(1, Session.Morning);
    private static readonly DaySession MondayAfternoon = new(1, Session.Afternoon);

    [Fact]
    public void A_correct_timetable_has_no_violations()
    {
        var school = new SmallSchool(periods: 4)
            .AddRoom(1)
            .AddRoom(9, typeId: 5)
            .Assign(1, 1, lessons: 2, doublePeriods: 1, maxPerDay: 2, roomNeed: RoomNeed.Standard)
            .Assign(1, 2, lessons: 1, roomNeed: RoomNeed.Special, roomType: 5)
            .UseHomeRoom(1, 1)
            .Pin(2, 4, roomId: 9);

        AssertRules(school, [new(1, 2, 1), new(1, 3, 1), new(2, 4, 9)]);
    }

    [Fact]
    public void H01_teacher_clash() => AssertRules(
        new SmallSchool(periods: 1).Assign(1, 1, lessons: 1).Assign(2, 1, lessons: 1),
        [new(1, 1, null), new(2, 1, null)],
        HardRule.TeacherClash);

    [Fact]
    public void H02_class_clash() => AssertRules(
        new SmallSchool(periods: 1).Assign(1, 1, lessons: 1).Assign(1, 2, lessons: 1),
        [new(1, 1, null), new(2, 1, null)],
        HardRule.ClassClash);

    [Fact]
    public void H03_room_clash() => AssertRules(
        new SmallSchool(periods: 1)
            .AddRoom(1)
            .Assign(1, 1, lessons: 1, roomNeed: RoomNeed.Standard)
            .Assign(2, 2, lessons: 1, roomNeed: RoomNeed.Standard),
        [new(1, 1, 1), new(2, 1, 1)],
        HardRule.RoomClash);

    [Fact]
    public void H04_unknown_slot() => AssertRules(
        new SmallSchool(periods: 1).Assign(1, 1, lessons: 1), [new(1, 99, null)], HardRule.UnknownSlot);

    [Fact]
    public void H05_session_not_allowed() => AssertRules(
        new SmallSchool(periods: 1).AddSession(MondayAfternoon, periods: 1).Assign(1, 1, lessons: 1),
        [new(1, 2, null)],
        HardRule.SessionNotAllowed);

    [Fact]
    public void H06_pinned_lesson_in_another_slot() => AssertRules(
        new SmallSchool(periods: 2).Assign(1, 1, lessons: 1).Pin(1, 1),
        [new(1, 2, null)],
        HardRule.PinnedLessonMoved);

    [Fact]
    public void H06_pinned_lesson_in_another_room() => AssertRules(
        new SmallSchool(periods: 1)
            .AddRoom(1).AddRoom(2)
            .Assign(1, 1, lessons: 1, roomNeed: RoomNeed.Standard)
            .Pin(1, 1, roomId: 1),
        [new(1, 1, 2)],
        HardRule.PinnedLessonMoved);

    [Fact]
    public void H07_unknown_assignment() => AssertRules(
        new SmallSchool(periods: 2).Assign(1, 1, lessons: 1),
        [new(1, 1, null), new(99, 2, null)],
        HardRule.InvalidAssignment);

    [Theory]
    [InlineData(SubjectKind.Academic, true)]
    [InlineData(SubjectKind.Activity, false)]
    public void H07_only_activities_may_differ_from_the_subject_of_the_teacher(SubjectKind kind, bool isViolation)
    {
        var input = new SmallSchool(periods: 1).Assign(1, 1, lessons: 1).Build();
        input = input with
        {
            Subjects = [input.Subjects[0] with { Kind = kind }],
            Teachers = [input.Teachers[0] with { SubjectId = 2 }],
        };

        AssertRules(input, [new(1, 1, null)], isViolation ? [HardRule.InvalidAssignment] : []);
    }

    [Theory]
    [InlineData(RoomNeed.Standard, 1L, true)]
    [InlineData(RoomNeed.Standard, 2L, false)] // Not the home room
    [InlineData(RoomNeed.Standard, 9L, false)]
    [InlineData(RoomNeed.Standard, 99L, false)] // Unknown room
    [InlineData(RoomNeed.Standard, null, false)]
    [InlineData(RoomNeed.Special, 9L, true)]
    [InlineData(RoomNeed.Special, 8L, false)] // Another type
    [InlineData(RoomNeed.Special, 1L, false)]
    [InlineData(RoomNeed.Special, null, false)]
    [InlineData(RoomNeed.None, null, true)]
    [InlineData(RoomNeed.None, 1L, false)]
    public void H08_room_must_suit_the_lesson(RoomNeed need, long? roomId, bool isValid) => AssertRules(
        new SmallSchool(periods: 1)
            .AddRoom(1).AddRoom(2).AddRoom(8, typeId: 4).AddRoom(9, typeId: 5)
            .Assign(1, 1, lessons: 1, roomNeed: need, roomType: need == RoomNeed.Special ? 5 : null)
            .UseHomeRoom(1, 1),
        [new(1, 1, roomId)],
        isValid ? [] : [HardRule.UnsuitableRoom]);

    [Fact]
    public void H08_any_standard_room_is_fine_without_home_rooms() => AssertRules(
        new SmallSchool(periods: 1)
            .AddRoom(1).AddRoom(2).Assign(1, 1, lessons: 1, roomNeed: RoomNeed.Standard),
        [new(1, 1, 2)]);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void H09_wrong_lesson_count(int scheduled) => AssertRules(
        new SmallSchool(periods: 3).Assign(1, 1, lessons: 2),
        [.. Enumerable.Range(1, scheduled).Select(slot => new ScheduledLesson(1, slot, null))],
        HardRule.WrongLessonCount);

    [Fact]
    public void H10_gap_in_a_session() => AssertRules(
        new SmallSchool(periods: 4).Assign(1, 1, lessons: 3),
        [new(1, 1, null), new(1, 2, null), new(1, 4, null)],
        HardRule.GapInSession);

    [Fact]
    public void H10_free_time_between_sessions_is_allowed() => AssertRules(
        new SmallSchool(periods: 2)
            .AddSession(MondayAfternoon, periods: 2)
            .AllowSessions(1, MondayMorning, MondayAfternoon)
            .Assign(1, 1, lessons: 2),
        [new(1, 1, null), new(1, 4, null)]);

    [Fact]
    public void H11_three_lessons_in_a_row_are_only_one_pair() => AssertRules(
        new SmallSchool(periods: 3)
            .AddSession(MondayAfternoon, periods: 1)
            .AllowSessions(1, MondayMorning, MondayAfternoon)
            .Assign(1, 1, lessons: 4, doublePeriods: 2),
        [new(1, 1, null), new(1, 2, null), new(1, 3, null), new(1, 4, null)],
        HardRule.MissingDoublePeriod);

    [Fact]
    public void H11_four_lessons_in_a_row_are_two_pairs() => AssertRules(
        new SmallSchool(periods: 4).Assign(1, 1, lessons: 4, doublePeriods: 2),
        [new(1, 4, null), new(1, 2, null), new(1, 1, null), new(1, 3, null)]);

    [Fact]
    public void H12_daily_limit_counts_both_sessions() => AssertRules(
        new SmallSchool(periods: 1)
            .AddSession(MondayAfternoon, periods: 1)
            .AllowSessions(1, MondayMorning, MondayAfternoon)
            .Assign(1, 1, lessons: 2, maxPerDay: 1),
        [new(1, 1, null), new(1, 2, null)],
        HardRule.TooManyLessonsPerDay);

    [Fact]
    public void All_problems_are_reported_with_their_lessons()
    {
        var input = new SmallSchool(periods: 2).Assign(1, 1, lessons: 1).Assign(2, 1, lessons: 2).Build();
        ScheduledLesson first = new(1, 1, null);
        ScheduledLesson second = new(2, 1, null);

        var violations = TimetableValidator.Validate(input, [first, second]);

        Assert.Equal(2, violations.Count);
        Assert.Equal([first, second], Assert.Single(violations, item => item.Rule == HardRule.TeacherClash).Lessons);
        Assert.Equal(2, Assert.Single(violations, item => item.Rule == HardRule.WrongLessonCount).AssignmentId);
    }

    private static void AssertRules(SmallSchool school, ScheduledLesson[] lessons, params HardRule[] expected) =>
        AssertRules(school.Build(), lessons, expected);

    private static void AssertRules(SchedulingInput input, ScheduledLesson[] lessons, params HardRule[] expected) =>
        Assert.Equal(expected, TimetableValidator.Validate(input, lessons).Select(item => item.Rule));
}

using System.Text.Json;
using SmartTimetable.Domain.Academic;
using SmartTimetable.SchedulingTests.Data;

namespace SmartTimetable.SchedulingTests;

public class SchoolGeneratorTests
{
    private const int SlotsPerClass = SchoolGenerator.DaysPerWeek * SchoolGenerator.PeriodsPerSession;

    public static TheoryData<int, int> Schools => new()
    {
        { 2, 1 }, { 7, 1 }, { 40, 1 }, { 60, 1 }, { 80, 1 }, { 40, 2 }, { 60, 3 }, { 80, 4 },
    };

    [Fact]
    public void Same_seed_gives_the_same_school()
    {
        var first = JsonSerializer.Serialize(SchoolGenerator.Create(40, seed: 7));
        var second = JsonSerializer.Serialize(SchoolGenerator.Create(40, seed: 7));
        var other = JsonSerializer.Serialize(SchoolGenerator.Create(40, seed: 8));

        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
    }

    [Theory]
    [MemberData(nameof(Schools))]
    public void Teachers_teach_one_academic_subject(int classCount, int seed)
    {
        var school = SchoolGenerator.Create(classCount, seed);
        var subjects = school.Subjects.ToDictionary(subject => subject.Id);
        var teachers = school.Teachers.ToDictionary(teacher => teacher.Id);

        Assert.All(
            school.Assignments.Where(item => subjects[item.SubjectId].Kind == SubjectKind.Academic),
            item => Assert.Equal(teachers[item.TeacherId].SubjectId, item.SubjectId));
    }

    [Fact]
    public void Some_teachers_teach_several_classes()
    {
        var school = SchoolGenerator.Create(40, seed: 1);

        Assert.Contains(
            school.Assignments.GroupBy(item => item.TeacherId),
            group => group.Select(item => item.ClassId).Distinct().Count() > 1);
    }

    [Theory]
    [MemberData(nameof(Schools))]
    public void Homeroom_teachers_lead_one_class_that_they_teach(int classCount, int seed)
    {
        var school = SchoolGenerator.Create(classCount, seed);
        var subjects = school.Subjects.ToDictionary(subject => subject.Id);

        Assert.Equal(classCount, school.Classes.Select(item => item.HomeroomTeacherId).Distinct().Count());
        Assert.All(school.Classes, item => Assert.Contains(
            school.Assignments,
            assignment => assignment.ClassId == item.Id
                && assignment.TeacherId == item.HomeroomTeacherId
                && subjects[assignment.SubjectId].Kind == SubjectKind.Academic));
    }

    [Theory]
    [MemberData(nameof(Schools))]
    public void Lessons_fit_into_the_available_slots(int classCount, int seed)
    {
        var school = SchoolGenerator.Create(classCount, seed);

        Assert.All(
            school.Assignments.GroupBy(item => item.ClassId),
            group => Assert.InRange(group.Sum(item => item.LessonsPerWeek), 1, SlotsPerClass - 1));
        Assert.All(
            school.Assignments.GroupBy(item => item.TeacherId),
            group => Assert.InRange(group.Sum(item => item.LessonsPerWeek), 1, 19));
    }

    [Theory]
    [MemberData(nameof(Schools))]
    public void Special_rooms_can_hold_all_their_lessons(int classCount, int seed)
    {
        var school = SchoolGenerator.Create(classCount, seed);
        var special = school.Subjects.Where(subject => subject.RoomNeed == RoomNeed.Special).ToList();
        var sessions = school.Classes.ToDictionary(item => item.Id, item => item.AllowedSessions[0].Session);

        Assert.All(special, subject =>
        {
            var capacity = school.Rooms.Count(room => room.RoomTypeId == subject.RoomTypeId) * SlotsPerClass;
            Assert.All(
                school.Assignments.Where(item => item.SubjectId == subject.Id).GroupBy(item => sessions[item.ClassId]),
                group => Assert.InRange(group.Sum(item => item.LessonsPerWeek), 1, capacity));
        });
    }

    [Theory]
    [MemberData(nameof(Schools))]
    public void Pinned_lessons_do_not_clash(int classCount, int seed)
    {
        var school = SchoolGenerator.Create(classCount, seed);
        var assignments = school.Assignments.ToDictionary(item => item.Id);

        Assert.Equal(2 * classCount, school.PinnedLessons.Count);
        Assert.Distinct(school.PinnedLessons.Select(pin => (pin.SlotId, assignments[pin.AssignmentId].ClassId)));
        Assert.Distinct(school.PinnedLessons.Select(pin => (pin.SlotId, assignments[pin.AssignmentId].TeacherId)));
    }
}

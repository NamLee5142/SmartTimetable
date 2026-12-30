using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Api.Academic;
using SmartTimetable.Api.Paging;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.IntegrationTests;

public sealed class AssignmentTests : SchoolDataTestBase
{
    /// <summary>The built-in activities.</summary>
    private const long FlagCeremony = 1;
    private const long ClassMeeting = 2;

    [Fact]
    public async Task A_teacher_teaches_one_subject_to_several_classes()
    {
        var school = await CreateSchool();

        var first = await Create(school.Assignments, Assignment(school.First, school.Maths, school.An, 4, 1, 2));
        await Create(school.Assignments, Assignment(school.Second, school.Maths, school.An, 4));
        await AssertInvalid(
            "POST", school.Assignments, Assignment(school.First, school.Physics, school.An, 2),
            "teacherId", "other_subject");

        var rows = await List<AssignmentDetails>($"{school.Assignments}?teacherId={school.An}");
        Assert.Equal([school.First, school.Second], rows.Select(row => row.ClassId));
        Assert.Equal(
            new AssignmentDetails(first, school.First, school.Maths, school.An, 4, 1, 2, true, false, 1), rows[0]);
        Assert.Single(await List<AssignmentDetails>($"{school.Assignments}?classId={school.First}"));
        Assert.Empty(await List<AssignmentDetails>($"{school.Assignments}?subjectId={school.Physics}"));
    }

    [Fact]
    public async Task Wrong_assignments_are_refused()
    {
        var school = await CreateSchool();
        var address = school.Assignments;
        var maths = await Create(address, Assignment(school.First, school.Maths, school.An, 4));
        var third = await CreateClass(school.Year, "10A3");

        await Send("POST", address, Assignment(school.First, school.Maths, school.An, 3))
            .AssertProblemAsync(HttpStatusCode.Conflict, "subject_already_assigned");
        await AssertInvalid("POST", address, Assignment(third, school.Maths, school.An, 4), "classId", "not_set_up");
        await AssertInvalid("POST", address, Assignment(999, school.Maths, school.An, 4), "classId", "unknown");
        await AssertInvalid("POST", address, Assignment(school.First, 999, school.An, 4), "subjectId", "unknown");
        await AssertInvalid("POST", address, Assignment(school.First, school.Physics, 999, 4), "teacherId", "unknown");
        await AssertInvalid("POST", address, Assignment(school.First, school.Physics, null, 4), "teacherId", "required");
        await AssertInvalid("POST", address, Assignment(school.First, school.Physics, school.Binh, 3, 2), "doublePeriodCount", "too_many");
        await AssertInvalid("POST", address, new { }, "lessonsPerWeek", "required");
        await AssertInvalid(
            "PUT", $"/api/teaching-assignments/{maths}", Change(school.Binh, 4, 1), "teacherId", "other_subject");
        await Send("PUT", $"/api/teaching-assignments/{maths}", Change(school.An, 4, 2))
            .AssertProblemAsync(HttpStatusCode.Conflict, "changed_by_someone_else");
        await Send("PUT", "/api/teaching-assignments/999", Change(school.An, 4, 1))
            .AssertProblemAsync(HttpStatusCode.NotFound, "teaching_assignment_not_found");
    }

    [Fact]
    public async Task An_ended_assignment_makes_room_for_a_new_one()
    {
        var school = await CreateSchool();
        var cuong = await CreateTeacher("GV03", school.Maths);
        var old = await Create(school.Assignments, Assignment(school.First, school.Maths, school.An, 4));
        await Put($"/api/teaching-assignments/{old}", Change(school.An, 4, 1, isActive: false));

        var current = await Create(school.Assignments, Assignment(school.First, school.Maths, cuong, 5));
        await Send("PUT", $"/api/teaching-assignments/{old}", Change(school.An, 4, 2))
            .AssertProblemAsync(HttpStatusCode.Conflict, "subject_already_assigned");
        await Put($"/api/teaching-assignments/{current}", Change(school.An, 3, 1));

        var rows = await List<AssignmentDetails>(school.Assignments);
        Assert.Equal([(false, 4), (true, 3)], rows.Select(row => (row.IsActive, row.LessonsPerWeek)));
        Assert.Equal(school.An, rows[1].TeacherId);
    }

    [Fact]
    public async Task The_subject_of_a_teacher_with_assignments_cannot_change()
    {
        var school = await CreateSchool();
        var assignment = await Create(school.Assignments, Assignment(school.First, school.Maths, school.An, 4));
        var teacher = $"/api/teachers/{school.An}";

        await AssertInvalid(
            "PUT", teacher, Teacher("GV01", school.Physics, version: 1), "subjectId", "has_assignments");

        // After the change the old assignment no longer fits the teacher
        await Put($"/api/teaching-assignments/{assignment}", Change(school.An, 4, 1, isActive: false));
        await Put(teacher, Teacher("GV01", school.Physics, version: 1));
        await AssertInvalid(
            "PUT", $"/api/teaching-assignments/{assignment}", Change(school.An, 4, 2), "teacherId", "other_subject");
    }

    [Fact]
    public async Task Activities_go_to_the_homeroom_teacher_unless_somebody_else_is_chosen()
    {
        var school = await CreateSchool();
        await AssertInvalid(
            "POST", school.Assignments, Assignment(school.Second, FlagCeremony, null, 1),
            "teacherId", "no_homeroom_teacher");

        await Create(school.Assignments, Assignment(school.First, FlagCeremony, null, 1));
        await Create(school.Assignments, Assignment(school.First, ClassMeeting, school.Binh, 1));

        var rows = await List<AssignmentDetails>(school.Assignments);
        Assert.Equal([school.An, school.Binh], rows.Select(row => row.TeacherId));
        Assert.Equal([false, true], rows.Select(row => row.DiffersFromHomeroomTeacher));
    }

    [Fact]
    public async Task A_new_homeroom_teacher_takes_over_the_activities_of_the_old_one()
    {
        var school = await CreateSchool();
        var cuong = await CreateTeacher("GV03", school.Maths);
        var maths = await Create(school.Assignments, Assignment(school.First, school.Maths, school.An, 4));
        var ceremony = await Create(school.Assignments, Assignment(school.First, FlagCeremony, null, 1));
        var meeting = await Create(school.Assignments, Assignment(school.First, ClassMeeting, school.Binh, 1));
        var settings = $"/api/semesters/{school.Semester}/classes/{school.First}";

        await Put(settings, Settings(cuong, null, 1));

        var rows = (await List<AssignmentDetails>(school.Assignments)).ToDictionary(row => row.Id);
        Assert.Equal((school.An, false), (rows[maths].TeacherId, rows[maths].DiffersFromHomeroomTeacher));
        Assert.Equal((cuong, false, 2), (rows[ceremony].TeacherId, rows[ceremony].DiffersFromHomeroomTeacher, rows[ceremony].Version));
        Assert.Equal((school.Binh, true, 1), (rows[meeting].TeacherId, rows[meeting].DiffersFromHomeroomTeacher, rows[meeting].Version));
        var log = (await Manager.GetFromJsonAsync<Page<AuditLogEntry>>(
            "/api/audit-logs?action=TEACHING_ASSIGNMENT_CHANGED"))!;
        Assert.Equal(ceremony, Assert.Single(log.Items).EntityId);
        Assert.Contains($"\"teacherId\":{cuong}", log.Items[0].NewValue, StringComparison.Ordinal);

        // Without a new homeroom teacher nothing moves, and both activities need a look
        await Put(settings, Settings(null, null, 2));
        rows = (await List<AssignmentDetails>(school.Assignments)).ToDictionary(row => row.Id);
        Assert.Equal(cuong, rows[ceremony].TeacherId);
        Assert.True(rows[ceremony].DiffersFromHomeroomTeacher);
        Assert.True(rows[meeting].DiffersFromHomeroomTeacher);

        // The next homeroom teacher takes over all of them. What should stay is changed back by hand.
        await Put(settings, Settings(school.An, null, 3));
        rows = (await List<AssignmentDetails>(school.Assignments)).ToDictionary(row => row.Id);
        Assert.Equal([school.An, school.An], new[] { rows[ceremony].TeacherId, rows[meeting].TeacherId });
        await Put($"/api/teaching-assignments/{meeting}", Change(school.Binh, 1, rows[meeting].Version));
        await Put(settings, Settings(school.An, null, 4));
        rows = (await List<AssignmentDetails>(school.Assignments)).ToDictionary(row => row.Id);
        Assert.Equal(school.Binh, rows[meeting].TeacherId);
        Assert.Equal((school.An, 1), (rows[maths].TeacherId, rows[maths].Version));
    }

    [Fact]
    public async Task A_new_semester_takes_over_the_current_assignments()
    {
        var school = await CreateSchool();
        await Create(school.Assignments, Assignment(school.First, school.Maths, school.An, 4, 1, 2));
        var ended = await Create(school.Assignments, Assignment(school.First, school.Physics, school.Binh, 2));
        await Put($"/api/teaching-assignments/{ended}", Change(school.Binh, 2, 1, isActive: false));

        var next = await CreateSemester(school.Year, "HK2", "2027-01-18", "2027-05-31", school.Semester);

        var row = Assert.Single(await List<AssignmentDetails>($"/api/semesters/{next.Id}/teaching-assignments"));
        Assert.Equal(
            (school.First, school.Maths, school.An, 4, 1, 2),
            (row.ClassId, row.SubjectId, row.TeacherId, row.LessonsPerWeek, row.DoublePeriodCount, row.MaxLessonsPerDay));
        Assert.Equal(2, (await List<AssignmentDetails>(school.Assignments)).Count);
    }

    [Fact]
    public async Task The_database_refuses_wrong_assignments()
    {
        var school = await CreateSchool();
        await Create(school.Assignments, Assignment(school.First, school.Maths, school.An, 4, 1, 2));
        await CreateSemester(school.Year, "HK2", "2027-01-18", "2027-05-31", null);
        await using var scope = Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>().Database;

        foreach (var statement in new[]
        {
            "UPDATE teaching_assignments SET lessons_per_week = 1",
            "UPDATE teaching_assignments SET max_lessons_per_day = 1",
            "UPDATE teaching_assignments SET semester_id = (SELECT max(id) FROM semesters)",
            """
            INSERT INTO teaching_assignments
                (semester_id, class_semester_id, subject_id, teacher_id, lessons_per_week, is_active, row_version)
            SELECT semester_id, class_semester_id, subject_id, teacher_id, 1, 1, 1 FROM teaching_assignments
            """,
        })
        {
            await Assert.ThrowsAsync<SqliteException>(() => database.ExecuteSqlRawAsync(statement));
        }
    }

    /// <summary>
    /// An teaches Maths and is homeroom teacher of the first class. Binh teaches Physics. The second class has no
    /// homeroom teacher.
    /// </summary>
    private async Task<School> CreateSchool()
    {
        var (year, semester, _) = await CreateCalendar();
        var (maths, physics) = (await CreateSubject("TOAN"), await CreateSubject("LY"));
        var (an, binh) = (await CreateTeacher("GV01", maths), await CreateTeacher("GV02", physics));
        var (first, second) = (await CreateClass(year, "10A1"), await CreateClass(year, "10A2"));
        await Put($"/api/semesters/{semester}/classes/{first}", Settings(an, null, 0));
        await Put($"/api/semesters/{semester}/classes/{second}", Settings(null, null, 0));
        return new School(year, semester, maths, physics, an, binh, first, second);
    }

    private static object Assignment(
        long classId, long subjectId, long? teacherId, int lessonsPerWeek, int? pairs = null, int? maxPerDay = null) =>
        new { classId, subjectId, teacherId, lessonsPerWeek, doublePeriodCount = pairs, maxLessonsPerDay = maxPerDay };

    private static object Change(long teacherId, int lessonsPerWeek, int version, bool isActive = true) =>
        new { teacherId, lessonsPerWeek, version, isActive };

    private sealed record School(
        long Year, long Semester, long Maths, long Physics, long An, long Binh, long First, long Second)
    {
        public string Assignments => $"/api/semesters/{Semester}/teaching-assignments";
    }
}

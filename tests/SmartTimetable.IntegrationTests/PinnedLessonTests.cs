using System.Net;
using System.Net.Http.Json;
using SmartTimetable.Api.Academic;
using SmartTimetable.Api.Paging;
using SmartTimetable.Infrastructure.Audit;

namespace SmartTimetable.IntegrationTests;

public sealed class PinnedLessonTests : SchoolDataTestBase
{
    private const long FlagCeremony = 1;

    [Fact]
    public async Task A_lesson_can_be_pinned_and_unpinned()
    {
        var school = await CreateSchool();

        var id = await Create(school.Pinned, Pin(school.Maths1, school.Slots[0]));

        var row = Assert.Single(await List<PinnedLessonDetails>(school.Pinned));
        Assert.Equal((id, school.Maths1, school.Slots[0], null), (row.Id, row.TeachingAssignmentId, row.TimeSlotId, row.Problem));
        await Manager.DeleteAsync($"/api/pinned-lessons/{id}").AssertStatusAsync(HttpStatusCode.NoContent);
        await Manager.DeleteAsync($"/api/pinned-lessons/{id}")
            .AssertProblemAsync(HttpStatusCode.NotFound, "pinned_lesson_not_found");
        Assert.Empty(await List<PinnedLessonDetails>(school.Pinned));
        var log = (await Manager.GetFromJsonAsync<Page<AuditLogEntry>>(
            $"/api/audit-logs?entityType=TeachingAssignment&entityId={school.Maths1}"))!;
        Assert.Equal(
            ["LESSON_UNPINNED", "LESSON_PINNED", "TEACHING_ASSIGNMENT_CREATED"], log.Items.Select(item => item.Action));
    }

    [Fact]
    public async Task Impossible_pins_are_refused()
    {
        var school = await CreateSchool();
        var (monday, tuesday) = (school.Slots[0], school.Slots[3]);
        var physics = await Assign(school, school.First, school.Physics, school.Binh, 2);
        await Create(school.Pinned, Pin(school.Maths1, monday));

        await AssertRefused(school, Pin(school.Maths1, monday), "timeSlotId", "already_pinned");
        await AssertRefused(school, Pin(physics, monday), "timeSlotId", "class_busy");
        await AssertRefused(school, Pin(school.Maths2, monday), "timeSlotId", "teacher_busy");
        await AssertRefused(school, Pin(school.Maths1, school.Slots[1]), "timeSlotId", "daily_limit");
        await AssertRefused(school, Pin(school.Maths2, tuesday), "timeSlotId", "class_not_in_session");
        await AssertRefused(school, Pin(school.Maths1, 999), "timeSlotId", "unknown");
        await AssertRefused(school, Pin(999, monday), "teachingAssignmentId", "unknown");
        await AssertRefused(school, new { }, "timeSlotId", "required");

        await Create(school.Pinned, Pin(school.Maths1, tuesday));
        await Put($"/api/teaching-assignments/{school.Maths1}", Change(school.An, 2, 1));
        await AssertRefused(school, Pin(school.Maths1, school.Slots[4]), "timeSlotId", "all_lessons_pinned");
    }

    [Fact]
    public async Task The_room_of_a_pinned_lesson_has_to_fit()
    {
        var school = await CreateSchool();
        var type = await Create("/api/room-types", new { name = "Phòng máy" });
        var lab = await Create("/api/rooms", new { code = "LAB", name = "Phòng máy 1", roomTypeId = type });
        var room = await Create("/api/rooms", new { code = "A101", name = "Phòng 101" });
        var physics = await Assign(school, school.Second, school.Physics, school.Binh, 2);
        var ceremony = await Assign(school, school.First, FlagCeremony, school.An, 1);

        await AssertRefused(school, Pin(school.Maths1, school.Slots[0], lab), "roomId", "unsuitable");
        await AssertRefused(school, Pin(ceremony, school.Slots[0], room), "roomId", "unsuitable");
        await AssertRefused(school, Pin(school.Maths1, school.Slots[0], 999), "roomId", "unknown");
        await Create(school.Pinned, Pin(school.Maths1, school.Slots[0], room));
        await AssertRefused(school, Pin(physics, school.Slots[0], room), "roomId", "room_busy");

        // With fixed rooms a class stays in its own room
        await Put(
            $"/api/semesters/{school.Semester}",
            new
            {
                name = "HK1",
                startDate = "2026-09-05",
                endDate = "2027-01-17",
                classesHaveFixedRoom = true,
                timetableVisibility = "SCHOOL",
                version = 2,
            });
        Assert.Equal("unsuitable", Assert.Single(await List<PinnedLessonDetails>(school.Pinned)).Problem);
    }

    [Fact]
    public async Task The_flag_ceremony_of_all_classes_is_pinned_at_once()
    {
        var school = await CreateSchool();
        var first = await Assign(school, school.First, FlagCeremony, school.An, 1);
        var second = await Assign(school, school.Second, FlagCeremony, school.Binh, 1);
        var address = $"{school.Pinned}/by-subject";

        // The second class has no lessons on Tuesday
        var tuesday = await PinSubject(address, school.Slots[3]);
        Assert.Equal(1, tuesday.Pinned);
        Assert.Equal([new RefusedPin(second, school.Second, "class_not_in_session")], tuesday.Refused);

        await Manager.DeleteAsync($"{address}?subjectId={FlagCeremony}&timeSlotId={school.Slots[3]}")
            .AssertStatusAsync(HttpStatusCode.NoContent);
        var monday = await PinSubject(address, school.Slots[0]);
        Assert.Equal(2, monday.Pinned);
        Assert.Empty(monday.Refused);
        Assert.Equal(
            [first, second], (await List<PinnedLessonDetails>(school.Pinned)).Select(row => row.TeachingAssignmentId));
        Assert.Equal(0, (await PinSubject(address, school.Slots[0])).Pinned);
        await AssertInvalid(
            "POST", address, new { subjectId = school.Physics, timeSlotId = school.Slots[0] }, "subjectId", "not_assigned");
    }

    [Fact]
    public async Task Later_changes_that_break_a_pin_are_shown()
    {
        var school = await CreateSchool();
        var cuong = await CreateTeacher("GV03", school.Maths);
        await Put($"/api/teaching-assignments/{school.Maths2}", Change(cuong, 4, 1));
        await Create(school.Pinned, Pin(school.Maths1, school.Slots[0]));
        await Create(school.Pinned, Pin(school.Maths2, school.Slots[0]));

        await Put($"/api/teaching-assignments/{school.Maths2}", Change(school.An, 4, 2));

        Assert.Equal(
            ["teacher_busy", "teacher_busy"],
            (await List<PinnedLessonDetails>(school.Pinned)).Select(row => row.Problem));

        await Put($"/api/teaching-assignments/{school.Maths2}", Change(school.An, 4, 3, isActive: false));
        var left = Assert.Single(await List<PinnedLessonDetails>(school.Pinned));
        Assert.Equal((school.Maths1, null), (left.TeachingAssignmentId, left.Problem));
    }

    [Fact]
    public async Task Periods_with_pinned_lessons_cannot_be_removed()
    {
        var school = await CreateSchool();
        await Create(school.Pinned, Pin(school.Maths1, school.Slots[1]));
        var address = $"/api/semesters/{school.Semester}/time-slots";

        await Send("PUT", address, new { version = 2, sessions = new[] { Morning(1, 1), Morning(2, 3) } })
            .AssertProblemAsync(HttpStatusCode.Conflict, "removed_period_has_pinned_lessons");
        await Send("PUT", address, new { version = 2, sessions = new[] { Morning(2, 3) } })
            .AssertProblemAsync(HttpStatusCode.Conflict, "removed_period_has_pinned_lessons");
        await Put(address, new { version = 2, sessions = new[] { Morning(1, 2) } });
    }

    [Fact]
    public async Task A_new_semester_takes_over_the_pinned_lessons()
    {
        var school = await CreateSchool();
        await Create(school.Pinned, Pin(school.Maths1, school.Slots[4]));

        var next = await CreateSemester(school.Year, "HK2", "2027-01-18", "2027-05-31", school.Semester);

        var row = Assert.Single(await List<PinnedLessonDetails>($"/api/semesters/{next.Id}/pinned-lessons"));
        Assert.Equal((next.Sessions[1].Periods[1].Id, school.First, null), (row.TimeSlotId, row.ClassId, row.Problem));
        Assert.NotEqual(school.Slots[4], row.TimeSlotId);
    }

    /// <summary>
    /// Three periods on Monday and on Tuesday morning. The second class has lessons on Monday only. An teaches
    /// Maths to both classes, four lessons a week and one a day in the first class.
    /// </summary>
    private async Task<School> CreateSchool()
    {
        var year = await Create("/api/school-years", new { name = "Y1", startDate = "2026-09-05", endDate = "2027-05-31" });
        var semester = await CreateSemester(year, "HK1", "2026-09-05", "2027-01-17", null);
        await Put(
            $"/api/semesters/{semester.Id}/time-slots",
            new { version = 1, sessions = new[] { Morning(1, 3), Morning(2, 3) } });
        var week = (await Manager.GetFromJsonAsync<SemesterDetails>($"/api/semesters/{semester.Id}", Json))!.Sessions;
        var (maths, physics) = (await CreateSubject("TOAN"), await CreateSubject("LY"));
        var (an, binh) = (await CreateTeacher("GV01", maths), await CreateTeacher("GV02", physics));
        var (first, second) = (await CreateClass(year, "10A1"), await CreateClass(year, "10A2"));
        await Put($"/api/semesters/{semester.Id}/classes/{first}", Settings(null, null, 0, week[0].Id, week[1].Id));
        await Put($"/api/semesters/{semester.Id}/classes/{second}", Settings(null, null, 0, week[0].Id));
        var assignments = $"/api/semesters/{semester.Id}/teaching-assignments";
        return new School(
            year, semester.Id, maths, physics, an, binh, first, second,
            await Create(assignments, new { classId = first, subjectId = maths, teacherId = an, lessonsPerWeek = 4, maxLessonsPerDay = 1 }),
            await Create(assignments, new { classId = second, subjectId = maths, teacherId = an, lessonsPerWeek = 4 }),
            [.. week.SelectMany(session => session.Periods).Select(period => period.Id)]);
    }

    private Task<long> Assign(School school, long classId, long subjectId, long teacherId, int lessonsPerWeek) =>
        Create(
            $"/api/semesters/{school.Semester}/teaching-assignments",
            new { classId, subjectId, teacherId, lessonsPerWeek });

    private Task AssertRefused(School school, object pin, string field, string code) =>
        AssertInvalid("POST", school.Pinned, pin, field, code);

    private async Task<PinSubjectAnswer> PinSubject(string address, long timeSlotId)
    {
        using var response = await Send("POST", address, new { subjectId = FlagCeremony, timeSlotId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PinSubjectAnswer>())!;
    }

    private static object Pin(long teachingAssignmentId, long timeSlotId, long? roomId = null) =>
        new { teachingAssignmentId, timeSlotId, roomId };

    private static object Change(long teacherId, int lessonsPerWeek, int version, bool isActive = true) =>
        new { teacherId, lessonsPerWeek, maxLessonsPerDay = 1, version, isActive };

    private static object Morning(int dayOfWeek, int periods) => new
    {
        dayOfWeek,
        session = "MORNING",
        periods = Enumerable.Range(7, periods).Select(hour => new { start = $"{hour:00}:00:00", end = $"{hour:00}:45:00" }),
    };

    private sealed record School(
        long Year,
        long Semester,
        long Maths,
        long Physics,
        long An,
        long Binh,
        long First,
        long Second,
        long Maths1,
        long Maths2,
        IReadOnlyList<long> Slots)
    {
        public string Pinned => $"/api/semesters/{Semester}/pinned-lessons";
    }
}

using System.Net.Http.Json;
using SmartTimetable.Api.Academic;
using SmartTimetable.Infrastructure.Audit;

namespace SmartTimetable.IntegrationTests;

/// <summary>People cannot read ids, so the audit log also answers with names.</summary>
public sealed class AuditNameTests : SchoolDataTestBase
{
    [Fact]
    public async Task Every_record_of_school_data_has_a_name()
    {
        var (year, semester, sessions) = await CreateCalendar();
        var maths = await CreateSubject("TOAN");
        var teacher = await CreateTeacher("GV01", maths);
        var type = await Create("/api/room-types", new { name = "Lab" });
        var room = await Create("/api/rooms", new { code = "P1", name = "Room 1", roomTypeId = type });
        var classId = await CreateClass(year, "10A1");
        await Put($"/api/semesters/{semester}/classes/{classId}", Settings(teacher, null, 0, sessions));
        var assignment = await Create(
            $"/api/semesters/{semester}/teaching-assignments",
            new { classId, subjectId = maths, teacherId = teacher, lessonsPerWeek = 2 });
        var details = await Manager.GetFromJsonAsync<SemesterDetails>($"/api/semesters/{semester}", Json);
        var slot = details!.Sessions[0].Periods[0].Id;
        await Create(
            $"/api/semesters/{semester}/pinned-lessons",
            new { teachingAssignmentId = assignment, timeSlotId = slot });
        await Put(
            $"/api/semesters/{semester}/school-rules/S05",
            new { type = "SOFT", weight = 50, isActive = true, parameters = new { subjectIds = new[] { maths } }, version = 0 });

        var page = (await Manager.GetFromJsonAsync<AuditLogPage>("/api/audit-logs?pageSize=100"))!;

        Assert.All(page.Items, log => Assert.NotNull(log.EntityName));
        string? NameOf(string action) => page.Items.First(log => log.Action == action).EntityName;
        Assert.Equal("Y1", NameOf("SCHOOL_YEAR_CREATED"));
        Assert.Equal("HK1, Y1", NameOf("SEMESTER_CREATED"));
        Assert.Equal("P1", NameOf("ROOM_CREATED"));
        Assert.Equal("GV01 Nguyễn Văn A", NameOf("TEACHER_CREATED"));
        Assert.Equal("10A1 (Y1)", NameOf("CLASS_SETTINGS_CHANGED"));
        Assert.Equal("TOAN 10A1 (HK1, Y1)", NameOf("LESSON_PINNED"));
        Assert.Equal("S05 (HK1, Y1)", NameOf("SCHOOL_RULE_CHANGED"));
        Assert.Equal("1 MORNING 1", page.Names["TimeSlot"][slot]);
        Assert.Equal("Lab", page.Names["RoomType"][type]);
        Assert.Equal("GV01 Nguyễn Văn A", page.Names["Teacher"][teacher]);
    }

    /// <summary>The subject appears only inside the parameters of the rule.</summary>
    [Fact]
    public async Task Names_inside_rule_parameters_are_found()
    {
        var (_, semester, _) = await CreateCalendar();
        var maths = await CreateSubject("TOAN");
        await Put(
            $"/api/semesters/{semester}/school-rules/S05",
            new { type = "SOFT", weight = 50, isActive = true, parameters = new { subjectIds = new[] { maths } }, version = 0 });

        var page = (await Manager.GetFromJsonAsync<AuditLogPage>("/api/audit-logs?action=SCHOOL_RULE_CHANGED"))!;

        Assert.Equal("TOAN", page.Names["Subject"][maths]);
    }
}

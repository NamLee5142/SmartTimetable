using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Api.Academic;
using SmartTimetable.Api.Paging;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.IntegrationTests;

public sealed class SchoolDataTests : SchoolDataTestBase
{
    [Fact]
    public async Task Flag_ceremony_and_class_meeting_exist_from_the_start()
    {
        var subjects = await List<SubjectDetails>("/api/subjects");

        Assert.Equal(["Chào cờ", "Sinh hoạt lớp"], subjects.Select(subject => subject.Name));
        Assert.All(subjects, subject => Assert.Equal(SubjectKind.Activity, subject.Kind));
        Assert.Equal([RoomNeed.None, RoomNeed.Standard], subjects.Select(subject => subject.RoomNeed));
    }

    [Fact]
    public async Task Rooms_and_subjects_can_be_created_and_changed()
    {
        var lab = await Create("/api/room-types", new { name = "Phòng máy" });
        var room = await Create("/api/rooms", new { code = "a101", name = "Phòng 101" });
        var subject = await Create(
            "/api/subjects",
            new { code = "tin", name = "Tin học", kind = "ACADEMIC", roomNeed = "SPECIAL", roomTypeId = lab });

        await Put($"/api/room-types/{lab}", new { name = "Phòng tin học" });
        await Put($"/api/rooms/{room}", new { code = "A101", name = "Phòng 101", roomTypeId = lab, isActive = false });
        await Put(
            $"/api/subjects/{subject}",
            new { code = "TIN", name = "Tin học", kind = "ACADEMIC", roomNeed = "STANDARD" });

        Assert.Equal("Phòng tin học", Assert.Single(await List<RoomTypeDetails>("/api/room-types")).Name);
        Assert.Equal(
            new RoomDetails(room, "A101", "Phòng 101", lab, false), Assert.Single(await List<RoomDetails>("/api/rooms")));
        Assert.Equal(
            new SubjectDetails(subject, "TIN", "Tin học", SubjectKind.Academic, RoomNeed.Standard, null, true),
            (await List<SubjectDetails>("/api/subjects")).Single(item => item.Id == subject));
    }

    [Fact]
    public async Task Wrong_rooms_and_subjects_are_refused()
    {
        var type = await Create("/api/room-types", new { name = "Phòng máy" });
        await Create("/api/rooms", new { code = "A101", name = "Phòng 101" });
        var maths = await CreateSubject("TOAN");

        await Send("POST", "/api/room-types", new { name = "phòng MÁY" }).AssertProblemAsync(HttpStatusCode.Conflict, "name_taken");
        await Send("POST", "/api/rooms", new { code = " a101", name = "x" }).AssertProblemAsync(HttpStatusCode.Conflict, "code_taken");
        await Send("PUT", "/api/rooms/999", new { code = "B1", name = "x" }).AssertProblemAsync(HttpStatusCode.NotFound, "room_not_found");
        await AssertInvalid("POST", "/api/rooms", new { code = "B1", name = "x", roomTypeId = 999 }, "roomTypeId", "unknown");
        await AssertInvalid("POST", "/api/subjects", new { }, "kind", "required");
        await AssertInvalid(
            "POST", "/api/subjects",
            new { code = "X", name = "x", kind = "ACADEMIC", roomNeed = "STANDARD", roomTypeId = type },
            "roomTypeId", "not_allowed");
        await AssertInvalid(
            "PUT", $"/api/subjects/{maths}",
            new { code = "TOAN", name = "x", kind = "ACTIVITY", roomNeed = "STANDARD" },
            "kind", "cannot_change");
    }

    [Fact]
    public async Task A_teacher_has_one_academic_subject_and_at_most_one_account()
    {
        var maths = await CreateSubject("TOAN");
        var old = await CreateSubject("CU", isActive: false);
        await Factory.CreateAccountAsync("Đức", false, RoleCodes.Teacher);
        var first = await Create(
            "/api/teachers", new { code = "gv01", fullName = " Nguyễn Văn Đức ", subjectId = maths, username = "đức" });
        var second = await CreateTeacher("GV02", maths);

        Assert.Equal(
            new TeacherDetails(first, "GV01", "Nguyễn Văn Đức", maths, "Đức", true, 1),
            await Manager.GetFromJsonAsync<TeacherDetails>($"/api/teachers/{first}"));
        var flagCeremony = (await List<SubjectDetails>("/api/subjects"))[0].Id;
        await AssertInvalid("POST", "/api/teachers", Teacher("GV03", flagCeremony), "subjectId", "not_academic");
        await AssertInvalid("POST", "/api/teachers", Teacher("GV03", old), "subjectId", "inactive");
        await AssertInvalid("POST", "/api/teachers", Teacher("GV03", 999), "subjectId", "unknown");
        await AssertInvalid("PUT", $"/api/teachers/{second}", Teacher("GV02", maths, "đức", 1), "username", "taken");
        await AssertInvalid("PUT", $"/api/teachers/{second}", Teacher("GV02", maths, "nobody", 1), "username", "unknown");
        await Send("PUT", $"/api/teachers/{second}", Teacher("GV01", maths, null, 1))
            .AssertProblemAsync(HttpStatusCode.Conflict, "code_taken");

        await Put($"/api/teachers/{first}", Teacher("GV01", maths, null, 1));
        await Send("PUT", $"/api/teachers/{first}", Teacher("GV01", maths, null, 1))
            .AssertProblemAsync(HttpStatusCode.Conflict, "changed_by_someone_else");
        await Put($"/api/teachers/{second}", Teacher("GV02", maths, "đức", 1));
        Assert.Equal([null, "Đức"], (await List<TeacherDetails>("/api/teachers")).Select(item => item.Username));
    }

    [Fact]
    public async Task The_audit_log_holds_no_names_of_teachers()
    {
        var maths = await CreateSubject("TOAN");
        var teacher = await CreateTeacher("GV01", maths);
        await Put(
            $"/api/teachers/{teacher}",
            new { code = "GV01", fullName = "Trần Thị Mai", subjectId = maths, version = 1 });

        var logs = (await Manager.GetFromJsonAsync<Page<AuditLogEntry>>("/api/audit-logs?entityType=Teacher"))!.Items;

        Assert.Equal(["TEACHER_CHANGED", "TEACHER_CREATED"], logs.Select(log => log.Action));
        Assert.Contains("\"nameChanged\":true", logs[0].NewValue, StringComparison.Ordinal);
        Assert.DoesNotContain("Mai", logs[0].NewValue, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Classes_belong_to_a_year_and_are_listed_in_natural_order()
    {
        var (year, _, _) = await CreateCalendar();
        var other = await Create("/api/school-years", new { name = "Y2", startDate = "2027-09-05", endDate = "2028-05-31" });
        var tenth = await CreateClass(year, "10A10");
        await CreateClass(year, "11A1", 11);
        await CreateClass(year, "10A2");
        await CreateClass(other, "10A2");

        await Send("POST", $"/api/school-years/{year}/classes", new { name = "10a2", grade = 10 })
            .AssertProblemAsync(HttpStatusCode.Conflict, "name_taken");
        await Send("POST", "/api/school-years/999/classes", new { name = "10A2", grade = 10 })
            .AssertProblemAsync(HttpStatusCode.NotFound, "school_year_not_found");
        await Put($"/api/classes/{tenth}", new { name = "10A10", grade = 10, isActive = false });

        var classes = await List<ClassDetails>($"/api/school-years/{year}/classes");
        Assert.Equal(["10A2", "10A10", "11A1"], classes.Select(item => item.Name));
        Assert.False(classes[1].IsActive);
    }

    [Fact]
    public async Task A_class_has_its_own_settings_in_each_semester()
    {
        var (year, semester, sessions) = await CreateCalendar();
        var maths = await CreateSubject("TOAN");
        var teacher = await CreateTeacher("GV01", maths);
        var room = await Create("/api/rooms", new { code = "A101", name = "Phòng 101" });
        var first = await CreateClass(year, "10A1");
        var second = await CreateClass(year, "10A2");
        var address = $"/api/semesters/{semester}/classes";

        await Put($"{address}/{first}", Settings(teacher, room, 0, sessions));
        await Put($"{address}/{second}", Settings(null, room, 0, sessions[0]));

        var rows = await List<ClassSettingsDetails>(address);
        Assert.Equal((teacher, room, 1), (rows[0].HomeroomTeacherId!.Value, rows[0].HomeRoomId!.Value, rows[0].Version));
        Assert.Equal(sessions, rows[0].AllowedSessionIds);
        Assert.Equal([sessions[0]], rows[1].AllowedSessionIds);

        await AssertInvalid("PUT", $"{address}/{second}", Settings(teacher, room, 1), "homeroomTeacherId", "taken");
        await AssertInvalid("PUT", $"{address}/{second}", Settings(999, null, 1), "homeroomTeacherId", "unknown");
        await AssertInvalid("PUT", $"{address}/{second}", Settings(null, 999, 1), "homeRoomId", "unknown");
        await AssertInvalid("PUT", $"{address}/{second}", Settings(null, null, 1, 999), "allowedSessionIds", "unknown");
        await Send("PUT", $"{address}/{second}", Settings(null, null, 0))
            .AssertProblemAsync(HttpStatusCode.Conflict, "changed_by_someone_else");
        await Put($"{address}/{second}", Settings(null, room, 1, sessions[1]));
        await Send("PUT", $"{address}/{second}", Settings(null, null, 1))
            .AssertProblemAsync(HttpStatusCode.Conflict, "changed_by_someone_else");
        await Send("PUT", $"{address}/999", Settings(null, null, 0))
            .AssertProblemAsync(HttpStatusCode.NotFound, "class_not_found");
    }

    [Fact]
    public async Task A_class_of_another_year_cannot_be_set_up()
    {
        var (_, semester, _) = await CreateCalendar();
        var other = await Create("/api/school-years", new { name = "Y2", startDate = "2027-09-05", endDate = "2028-05-31" });
        var stranger = await CreateClass(other, "10A1");

        await Send("PUT", $"/api/semesters/{semester}/classes/{stranger}", Settings(null, null, 0))
            .AssertProblemAsync(HttpStatusCode.NotFound, "class_not_found");
        Assert.Empty(await List<ClassSettingsDetails>($"/api/semesters/{semester}/classes"));
    }

    [Fact]
    public async Task Sessions_the_school_gives_up_are_taken_from_the_classes()
    {
        var (year, semester, sessions) = await CreateCalendar();
        var item = await CreateClass(year, "10A1");
        await Put($"/api/semesters/{semester}/classes/{item}", Settings(null, null, 0, sessions));

        await Put($"/api/semesters/{semester}/time-slots", new { version = 2, sessions = new[] { Morning(1) } });

        var row = Assert.Single(await List<ClassSettingsDetails>($"/api/semesters/{semester}/classes"));
        Assert.Equal([sessions[0]], row.AllowedSessionIds);
        Assert.Equal(2, row.Version);
    }

    [Fact]
    public async Task A_new_semester_takes_over_the_settings_of_the_classes()
    {
        var (year, semester, sessions) = await CreateCalendar();
        var maths = await CreateSubject("TOAN");
        var (stays, leaves) = (await CreateTeacher("GV01", maths), await CreateTeacher("GV02", maths));
        var (first, second) = (await CreateClass(year, "10A1"), await CreateClass(year, "10A2"));
        await Put($"/api/semesters/{semester}/classes/{first}", Settings(stays, null, 0, sessions[1]));
        await Put($"/api/semesters/{semester}/classes/{second}", Settings(leaves, null, 0));
        await Put(
            $"/api/teachers/{leaves}",
            new { code = "GV02", fullName = "x", subjectId = maths, isActive = false, version = 1 });

        var copy = await CreateSemester(year, "HK2", "2027-01-18", "2027-05-31", semester);

        var rows = await List<ClassSettingsDetails>($"/api/semesters/{copy.Id}/classes");
        Assert.Equal([stays, null], rows.Select(row => row.HomeroomTeacherId));
        Assert.Equal([copy.Sessions[1].Id], rows[0].AllowedSessionIds);
        Assert.DoesNotContain(copy.Sessions[1].Id, sessions);

        // A new school year has other classes, so only the week is taken over
        var next = await Create("/api/school-years", new { name = "Y2", startDate = "2027-09-05", endDate = "2028-05-31" });
        await CreateClass(next, "10A1");
        var later = await CreateSemester(next, "HK1", "2027-09-05", "2028-01-15", semester);
        Assert.Equal(2, later.Sessions.Count);
        Assert.Equal(0, Assert.Single(await List<ClassSettingsDetails>($"/api/semesters/{later.Id}/classes")).Version);
    }

    [Fact]
    public async Task The_database_refuses_wrong_values()
    {
        var maths = await CreateSubject("TOAN");
        await CreateTeacher("GV01", maths);
        await using var scope = Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>().Database;

        foreach (var statement in new[]
        {
            "UPDATE subjects SET kind = 'OTHER'",
            "UPDATE subjects SET room_need = 'SPECIAL'",
            "UPDATE teachers SET subject_id = 999",
            "UPDATE teachers SET user_id = 999",
            "DELETE FROM subjects WHERE code = 'TOAN'",
        })
        {
            await Assert.ThrowsAsync<SqliteException>(() => database.ExecuteSqlRawAsync(statement));
        }
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using SmartTimetable.Infrastructure.Import;

namespace SmartTimetable.IntegrationTests;

/// <summary>Imports are compared with one school: TOAN and VAN, GV01 and GV02 for TOAN, and the class 10A1.</summary>
public sealed class ImportPreviewTests : SchoolDataTestBase, IAsyncLifetime
{
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private long _year;
    private long _semester;
    private long[] _sessions = [];
    private long _maths;
    private long _teacher;
    private long _class;

    async Task IAsyncLifetime.InitializeAsync()
    {
        await InitializeAsync();
        (_year, _semester, _sessions) = await CreateCalendar();
        _maths = await CreateSubject("TOAN");
        await CreateSubject("VAN");
        _teacher = await CreateTeacher("GV01", _maths);
        await CreateTeacher("GV02", _maths);
        _class = await CreateClass(_year, "10A1");
        await Put($"{Classes}/{_class}", Settings(_teacher, null, 0, _sessions));
    }

    private string Classes => $"/api/semesters/{_semester}/classes";

    private string Assignments => $"/api/semesters/{_semester}/teaching-assignments";

    [Fact]
    public async Task A_whole_school_can_be_new_and_nothing_is_saved()
    {
        await Create("/api/room-types", new { name = "Phòng máy" });
        var plan = await Preview(book =>
        {
            Fill(book, "Môn học", 2, "TIN", "Tin học", "Văn hóa", "Chức năng", "phòng máy");
            Fill(book, "Phòng", 2, "p101", "Phòng 101");
            Fill(book, "Giáo viên", 2, "GV03", "Lê Bình", "tin");
            Fill(book, "Lớp", 2, "10A2", 10, "gv03", "P101", "Sáng");
            Fill(book, "Phân công", 2, "10a2", "TIN", "GV03", 2, 1, 2);
            Fill(book, "Phân công", 3, "10A2", "CHAOCO", "", 1);
        });

        Assert.Empty(plan.Errors);
        Assert.Equal([1, 1, 1, 1, 2], plan.Sheets.Select(sheet => sheet.Added));
        Assert.All(plan.Changes, change => Assert.True(change.IsNew));
        Assert.Equal(
            [
                new ImportValue("Tên lớp", null, "10A2"),
                new ImportValue("Khối", null, "10"),
                new ImportValue("Mã GVCN", null, "GV03"),
                new ImportValue("Mã phòng cố định", null, "P101"),
                new ImportValue("Buổi học", null, "Sáng"),
            ],
            plan.Changes.Single(change => change.Sheet == "Lớp").Values);

        // Activities without a teacher go to the homeroom teacher
        Assert.Contains(
            new ImportValue("Mã giáo viên", null, "GV03"),
            plan.Changes.Single(change => change.Name == "10A2, CHAOCO").Values);
        Assert.Equal(2, (await List<object>("/api/teachers")).Count);
        Assert.Single(await List<object>(Classes));
    }

    [Fact]
    public async Task Existing_records_show_old_and_new_values_and_empty_cells_change_nothing()
    {
        await Create(
            Assignments,
            new { classId = _class, subjectId = _maths, teacherId = _teacher, lessonsPerWeek = 4, doublePeriodCount = 1 });
        var plan = await Preview(book =>
        {
            Fill(book, "Môn học", 2, "toan", "Toán");
            Fill(book, "Giáo viên", 2, "GV01");
            Fill(book, "Lớp", 2, "10A1", 11);
            Fill(book, "Phân công", 2, "10A1", "TOAN", "GV02", 5);
        });

        Assert.Empty(plan.Errors);
        Assert.Equal(
            [
                ("TOAN", "Tên: TOAN > Toán"),
                ("10A1", "Khối: 10 > 11"),
                ("10A1, TOAN", "Mã giáo viên: GV01 > GV02; Số tiết mỗi tuần: 4 > 5"),
            ],
            plan.Changes.Select(change => (change.Name, Describe(change))));
        Assert.All(plan.Changes, change => Assert.False(change.IsNew));
        Assert.Equal(new ImportSheetSummary("Giáo viên", 0, 0, 1), plan.Sheets[2]);
    }

    [Fact]
    public async Task Every_mistake_is_reported_in_the_order_of_the_file()
    {
        await CreateSubject("CU", isActive: false);
        var plan = await Preview(book =>
        {
            Fill(book, "Môn học", 2, "TOAN", "", "Hoạt động");
            Fill(book, "Môn học", 3, "LY", "", "Văn hóa", "Thường", "Phòng lạ");
            Fill(book, "Môn học", 4, "HOA", "Hóa", "Văn hóa", "Chức năng");
            Fill(book, "Môn học", 5, "CU", "Cũ");
            Fill(book, "Giáo viên", 2, "GV 03", "A", "TOAN");
            Fill(book, "Giáo viên", 3, "GV04", "A", "XYZ");
            Fill(book, "Giáo viên", 4, "GV05", "A", "CHAOCO");
            Fill(book, "Giáo viên", 5, "GV06", "A", "CU");
            Fill(book, "Lớp", 2, "10A2", 13, "GV99", "P1", "Chiều");
            Fill(book, "Lớp", 3, "10A3", 10);
            Fill(book, "Phân công", 2, "10A9", "TOAN", "GV01", 4);
            Fill(book, "Phân công", 3, "10A1", "VAN", "GV01", 4);
            Fill(book, "Phân công", 4, "10A1", "TOAN", "", "x", 3);
            Fill(book, "Phân công", 5, "10A3", "CHAOCO", "", 1);
            Fill(book, "Phân công", 6, "10A1", "CHAOCO", "", 1, 1, 1);
        });

        Assert.Equal(
            [
                "Môn học 2 Loại: cannot_change",
                "Môn học 3 Tên: required",
                "Môn học 3 Loại phòng: unknown",
                "Môn học 4 Loại phòng: required",
                "Môn học 5 Mã: inactive",
                "Giáo viên 2 Mã: characters",
                "Giáo viên 3 Mã môn: unknown",
                "Giáo viên 4 Mã môn: not_academic",
                "Giáo viên 5 Mã môn: inactive",
                "Lớp 2 Khối: range",
                "Lớp 2 Mã GVCN: unknown",
                "Lớp 2 Mã phòng cố định: unknown",
                "Lớp 2 Buổi học: not_in_week",
                "Lớp 3 Buổi học: required",
                "Phân công 2 Tên lớp: unknown",
                "Phân công 3 Mã giáo viên: other_subject",
                "Phân công 4 Mã giáo viên: required",
                "Phân công 4 Số tiết mỗi tuần: whole_number",
                "Phân công 5 Mã giáo viên: no_homeroom_teacher",
                "Phân công 6 Số cặp tiết đôi: too_many",
                "Phân công 6 Tối đa tiết mỗi ngày: too_few_for_double_period",
            ],
            plan.Errors.Select(error => $"{error.Sheet} {error.Row} {error.Column}: {error.Code}"));
    }

    [Fact]
    public async Task Repeated_rows_are_all_reported()
    {
        var plan = await Preview(book =>
        {
            Fill(book, "Giáo viên", 2, "GV03", "A", "TOAN");
            Fill(book, "Giáo viên", 5, "gv03", "B", "TOAN");
            Fill(book, "Phân công", 2, "10A1", "TOAN", "GV01", 4);
            Fill(book, "Phân công", 3, "10a1", "toan", "GV02", 4);
            Fill(book, "Phân công", 4, "10A1", "CHAOCO", "GV02", 1);
        });

        Assert.Equal(
            [("Giáo viên", 2), ("Giáo viên", 5), ("Phân công", 2), ("Phân công", 3)],
            plan.Errors.Select(error => (error.Sheet, error.Row)));
        Assert.All(plan.Errors, error => Assert.Equal("repeated", error.Code));
    }

    [Fact]
    public async Task Homeroom_teachers_can_be_exchanged_but_not_shared()
    {
        var other = await CreateClass(_year, "10A2");
        var second = (await List<IdOnly>("/api/teachers"))[1].Id;
        await Put($"{Classes}/{other}", Settings(second, null, 0, _sessions));

        var exchange = await Preview(book =>
        {
            Fill(book, "Lớp", 2, "10A1", "", "GV02");
            Fill(book, "Lớp", 3, "10A2", "", "GV01");
        });
        var shared = await Preview(book => Fill(book, "Lớp", 2, "10A1", "", "GV02"));

        Assert.Empty(exchange.Errors);
        Assert.Equal(2, exchange.Changes.Count);
        Assert.Equal(new ImportError("taken", "Lớp", 2, "Mã GVCN"), Assert.Single(shared.Errors));
    }

    [Fact]
    public async Task Activities_follow_a_new_homeroom_teacher_unless_the_file_names_somebody()
    {
        await Create(Assignments, new { classId = _class, subjectId = 1, lessonsPerWeek = 1 });
        await Create(Assignments, new { classId = _class, subjectId = 2, lessonsPerWeek = 1 });

        var plan = await Preview(book =>
        {
            Fill(book, "Lớp", 2, "10A1", "", "GV02");
            Fill(book, "Phân công", 2, "10A1", "SHL", "GV01");
        });

        Assert.Empty(plan.Errors);
        var moved = plan.Changes.Single(change => change.Sheet == "Phân công");
        Assert.Equal("10A1, CHAOCO", moved.Name);
        Assert.Null(moved.Row);
        Assert.Equal("Mã giáo viên: GV01 > GV02", Describe(moved));
    }

    /// <summary>The teacher may change the subject only when nobody of another subject is left teaching.</summary>
    [Fact]
    public async Task A_teacher_with_assignments_cannot_change_the_subject()
    {
        await Create(Assignments, new { classId = _class, subjectId = _maths, teacherId = _teacher, lessonsPerWeek = 4 });

        var refused = await Preview(book => Fill(book, "Giáo viên", 2, "GV01", "", "VAN"));
        var handedOver = await Preview(book =>
        {
            Fill(book, "Giáo viên", 2, "GV01", "", "VAN");
            Fill(book, "Phân công", 2, "10A1", "TOAN", "GV02");
        });
        Assert.Equal(new ImportError("has_assignments", "Giáo viên", 2, "Mã môn"), Assert.Single(refused.Errors));
        Assert.Empty(handedOver.Errors);

        // The assignment of the first semester does not appear in a file for the second
        var next = await CreateSemester(_year, "HK2", "2027-01-18", "2027-05-31", null);
        var later = await Preview(book => Fill(book, "Giáo viên", 2, "GV01", "", "VAN"), next.Id);
        Assert.Equal("has_assignments", Assert.Single(later.Errors).Code);
    }

    [Fact]
    public async Task Sessions_chosen_one_by_one_are_shown()
    {
        await Put($"{Classes}/{_class}", Settings(_teacher, null, 1, _sessions[0]));

        var plan = await Preview(book => Fill(book, "Lớp", 2, "10A1", "", "", "", "Sáng"));

        Assert.Equal("Buổi học: Chọn riêng 1 buổi > Sáng", Describe(Assert.Single(plan.Changes)));
    }

    [Fact]
    public async Task A_subject_that_needs_no_special_room_loses_its_room_type()
    {
        var type = await Create("/api/room-types", new { name = "Lab" });
        await Create("/api/subjects", new { code = "LY", name = "Lý", kind = "ACADEMIC", roomNeed = "SPECIAL", roomTypeId = type });

        var plan = await Preview(book => Fill(book, "Môn học", 2, "LY", "", "", "Thường"));
        var wrong = await Preview(book => Fill(book, "Môn học", 2, "TOAN", "", "", "", "Lab"));

        Assert.Empty(plan.Errors);
        Assert.Equal(
            "Phòng cần dùng: Chức năng > Thường; Loại phòng: Lab > ", Describe(Assert.Single(plan.Changes)));
        Assert.Equal(new ImportError("not_allowed", "Môn học", 2, "Loại phòng"), Assert.Single(wrong.Errors));
    }

    [Fact]
    public async Task Mistakes_in_the_structure_hide_what_follows_from_them()
    {
        var plan = await Preview(book =>
        {
            book.Worksheet("Giáo viên").Name = "GV";
            Fill(book, "Phân công", 2, "10A1", "TOAN", "GV77", 4);
        });

        Assert.Equal(new ImportError("sheet_missing", "Giáo viên"), Assert.Single(plan.Errors));
        Assert.Empty(plan.Changes);
    }

    [Fact]
    public async Task Unsuitable_uploads_are_refused()
    {
        await Send("text"u8.ToArray(), "text/plain", _semester)
            .AssertProblemAsync(HttpStatusCode.UnsupportedMediaType, "not_an_excel_file");
        await Send(new byte[ImportFileReader.MaxFileSize + 1], ExcelType, _semester)
            .AssertProblemAsync(HttpStatusCode.RequestEntityTooLarge, "file_too_large");
        await Send(ImportTemplate.Create(), ExcelType, 999)
            .AssertProblemAsync(HttpStatusCode.NotFound, "semester_not_found");

        using var response = await Send("text"u8.ToArray(), ExcelType, _semester);
        var plan = await response.Content.ReadFromJsonAsync<ImportPlan>();
        Assert.Equal(new ImportError("not_an_excel_file"), Assert.Single(plan!.Errors));
    }

    private sealed record IdOnly(long Id);

    private static string Describe(ImportChange change) =>
        string.Join("; ", change.Values.Select(value => $"{value.Column}: {value.Old} > {value.New}"));

    private async Task<ImportPlan> Preview(Action<XLWorkbook> fill, long? semester = null)
    {
        using var book = new XLWorkbook(new MemoryStream(ImportTemplate.Create()));
        fill(book);
        using var file = new MemoryStream();
        book.SaveAs(file);
        using var response = await Send(file.ToArray(), ExcelType, semester ?? _semester);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ImportPlan>())!;
    }

    private async Task<HttpResponseMessage> Send(byte[] file, string type, long semester)
    {
        using var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        return await Manager.PostAsync($"/api/imports/preview?semesterId={semester}", content);
    }

    /// <summary>Empty texts stand for cells that are left empty.</summary>
    private static void Fill(XLWorkbook book, string sheet, int row, params XLCellValue[] values)
    {
        for (var index = 0; index < values.Length; index++)
        {
            book.Worksheet(sheet).Cell(row, index + 1).Value = values[index];
        }
    }
}

using System.IO.Compression;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging.Abstractions;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Infrastructure.Import;

namespace SmartTimetable.UnitTests;

public sealed class ImportFileTests
{
    [Fact]
    public void The_empty_template_is_a_valid_file_without_rows()
    {
        var result = Read(_ => { });

        Assert.Empty(result.Errors);
        Assert.Empty(result.File!.Subjects);
        Assert.Empty(result.File.Rooms);
        Assert.Empty(result.File.Teachers);
        Assert.Empty(result.File.Classes);
        Assert.Empty(result.File.Assignments);
    }

    [Fact]
    public void Every_sheet_is_read()
    {
        var result = Read(book =>
        {
            Fill(book, "Môn học", 2, "TIN", "Tin học", "Văn hóa", "Chức năng", "Phòng máy");
            Fill(book, "Phòng", 2, "P101", "Phòng 101");
            Fill(book, "Giáo viên", 2, " GV01 ", "Nguyễn Đức Ánh", "TIN");
            Fill(book, "Lớp", 2, "10A1", 10, "GV01", "P101", "Cả ngày");
            Fill(book, "Phân công", 3, "10A1", "TIN", "GV01", 4, 1, 2);
        });

        Assert.Empty(result.Errors);
        Assert.Equal(
            new SubjectRow(2, "TIN", "Tin học", SubjectKind.Academic, RoomNeed.Special, "Phòng máy"),
            Assert.Single(result.File!.Subjects));
        Assert.Equal(new RoomRow(2, "P101", "Phòng 101", null), Assert.Single(result.File.Rooms));
        Assert.Equal(new TeacherRow(2, "GV01", "Nguyễn Đức Ánh", "TIN"), Assert.Single(result.File.Teachers));
        Assert.Equal(
            new ClassRow(2, "10A1", 10, "GV01", "P101", ClassSessions.All), Assert.Single(result.File.Classes));
        Assert.Equal(
            new AssignmentRow(3, "10A1", "TIN", "GV01", 4, 1, 2), Assert.Single(result.File.Assignments));
    }

    [Fact]
    public void Every_wrong_cell_is_reported_with_its_place()
    {
        var result = Read(book =>
        {
            Fill(book, "Môn học", 2, "TOAN", "Toán", "Chính", "Thường");
            Fill(book, "Lớp", 2, new DateTime(2026, 10, 1), 10.5, "GV01", true);

            // A date copied from another file brings its format along
            book.Worksheet("Lớp").Cell(2, 1).Style.NumberFormat.Format = "dd/mm/yyyy";
            Fill(book, "Phân công", 2, "10A1", "TOAN", "GV01", "bốn");
        });

        Assert.Equal(
            [
                new ImportError("choice", "Môn học", 2, "Loại"),
                new ImportError("date", "Lớp", 2, "Tên lớp"),
                new ImportError("whole_number", "Lớp", 2, "Khối"),
                new ImportError("text", "Lớp", 2, "Mã phòng cố định"),
                new ImportError("whole_number", "Phân công", 2, "Số tiết mỗi tuần"),
            ],
            result.Errors);
    }

    /// <summary>People paste from other files, where numbers and words look a little different.</summary>
    [Fact]
    public void Small_differences_do_not_matter()
    {
        var result = Read(book =>
        {
            Fill(book, "Môn học", 2, "TOAN", "Toán".Normalize(System.Text.NormalizationForm.FormD), " văn hoá ", "thuong");
            Fill(book, "Phòng", 2, 101, "   ");
            Fill(book, "Phòng", 4, " ", " ");
            Fill(book, "Lớp", 2, "10A1", " 10 ");
        });

        Assert.Empty(result.Errors);
        Assert.Equal(
            new SubjectRow(2, "TOAN", "Toán", SubjectKind.Academic, RoomNeed.Standard, null),
            Assert.Single(result.File!.Subjects));
        Assert.Equal(new RoomRow(2, "101", null, null), Assert.Single(result.File.Rooms));
        Assert.Equal(10, Assert.Single(result.File.Classes).Grade);
    }

    [Fact]
    public void Columns_may_be_moved_and_added()
    {
        var result = Read(book =>
        {
            book.Worksheet("Phòng").Column(1).InsertColumnsBefore(1);
            book.Worksheet("Phòng").Cell(1, 1).Value = "Ghi chú";
            Fill(book, "Phòng", 2, "x", "P101", "Phòng 101");
        });

        Assert.Empty(result.Errors);
        Assert.Equal(new RoomRow(2, "P101", "Phòng 101", null), Assert.Single(result.File!.Rooms));
    }

    [Fact]
    public void Missing_sheets_and_columns_are_not_ignored()
    {
        var result = Read(book =>
        {
            book.Worksheet("Phòng").Name = "Phòng học";
            book.Worksheet("Giáo viên").Cell(1, 3).Value = "Môn";
            book.Worksheet("Lớp").Cell(1, 9).Value = "Khối";
        });

        Assert.Equal(
            [
                new ImportError("sheet_missing", "Phòng"),
                new ImportError("column_missing", "Giáo viên", 1, "Mã môn"),
                new ImportError("column_twice", "Lớp", 1, "Khối"),
            ],
            result.Errors);
    }

    [Fact]
    public void Formulas_are_not_calculated()
    {
        var result = Read(book =>
        {
            Fill(book, "Lớp", 2, "10A1");
            book.Worksheet("Lớp").Cell(2, 2).FormulaA1 = "1/0";
        });

        Assert.Equal(new ImportError("formula", "Lớp", 2, "Khối"), Assert.Single(result.Errors));
    }

    [Fact]
    public void Only_a_limited_number_of_rows_is_read()
    {
        var result = Read(book =>
        {
            for (var row = 2; row <= ImportLayout.MaxRows + 2; row++)
            {
                book.Worksheet("Phòng").Cell(row, 1).Value = $"P{row}";
            }
        });

        Assert.Equal(new ImportError("too_many_rows", "Phòng"), Assert.Single(result.Errors));
        Assert.Equal(ImportLayout.MaxRows, result.File!.Rooms.Count);
    }

    [Fact]
    public void Files_that_are_not_from_excel_are_refused()
    {
        Assert.Equal("not_an_excel_file", ErrorOf("just text"u8.ToArray()));
        Assert.Equal("not_an_excel_file", ErrorOf([]));
        Assert.Equal("not_an_excel_file", ErrorOf(Zip(10)));
        Assert.Equal("not_an_excel_file", ErrorOf(ImportTemplate.Create()[..5000]));
    }

    [Fact]
    public void Files_with_macros_are_refused() =>
        Assert.Equal("macros_not_allowed", ErrorOf(Zip(10, "xl/vbaProject.bin")));

    [Fact]
    public void Files_that_are_too_large_are_refused()
    {
        Assert.Equal("file_too_large", ErrorOf(new byte[ImportFileReader.MaxFileSize + 1]));

        var small = Zip(101 * 1024 * 1024);
        Assert.True(small.Length < ImportFileReader.MaxFileSize);
        Assert.Equal("file_too_large", ErrorOf(small));
    }

    /// <summary>Excel allows at most 255 characters for the words of a list.</summary>
    [Fact]
    public void The_template_offers_the_choices_and_keeps_codes_as_text()
    {
        using var book = new XLWorkbook(new MemoryStream(ImportTemplate.Create()));

        Assert.Equal(["Hướng dẫn", .. ImportLayout.All.Select(sheet => sheet.Name)], book.Worksheets.Select(s => s.Name));
        var subjects = book.Worksheet("Môn học");
        Assert.Equal("Mã *", subjects.Cell(1, 1).GetString());
        Assert.Equal("@", subjects.Cell(2, 1).Style.NumberFormat.Format);
        Assert.Equal("\"Văn hóa,Hoạt động\"", subjects.Cell(2, 3).GetDataValidation().Value);
        Assert.All(ImportLayout.All.SelectMany(sheet => sheet.Columns), column =>
            Assert.True(string.Join(',', column.Choices ?? []).Length <= 255));
    }

    private static string ErrorOf(byte[] file)
    {
        var result = Read(file);
        Assert.Null(result.File);
        return Assert.Single(result.Errors).Code;
    }

    /// <summary>Reads the template after somebody filled it in.</summary>
    private static ImportReadResult Read(Action<XLWorkbook> fill)
    {
        using var book = new XLWorkbook(new MemoryStream(ImportTemplate.Create()));
        fill(book);
        using var file = new MemoryStream();
        book.SaveAs(file);
        return Read(file.ToArray());
    }

    private static ImportReadResult Read(byte[] file) =>
        new ImportFileReader(NullLogger<ImportFileReader>.Instance).Read(new MemoryStream(file));

    private static void Fill(XLWorkbook book, string sheet, int row, params XLCellValue[] values)
    {
        for (var index = 0; index < values.Length; index++)
        {
            book.Worksheet(sheet).Cell(row, index + 1).Value = values[index];
        }
    }

    private static byte[] Zip(int size, string name = "x")
    {
        using var file = new MemoryStream();
        using (var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        using (var entry = archive.CreateEntry(name).Open())
        {
            entry.Write(new byte[size]);
        }

        return file.ToArray();
    }
}

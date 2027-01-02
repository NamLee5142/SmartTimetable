using ClosedXML.Excel;

namespace SmartTimetable.Infrastructure.Import;

/// <summary>Creates the empty file that people fill in. It holds no data of the school.</summary>
public static class ImportTemplate
{
    private const double ColumnWidth = 22;

    public static byte[] Create()
    {
        using var book = new XLWorkbook();
        AddGuide(book.AddWorksheet("Hướng dẫn"));
        foreach (var sheet in ImportLayout.All)
        {
            AddSheet(book.AddWorksheet(sheet.Name), sheet);
        }

        using var file = new MemoryStream();
        book.SaveAs(file);
        return file.ToArray();
    }

    private static void AddGuide(IXLWorksheet sheet)
    {
        string[] notes =
        [
            "Nhập dữ liệu trường cho một học kỳ",
            "Hãy tạo học kỳ và khung tiết học trên phần mềm trước khi nhập file này.",
            "Điền vào các trang phía sau. Trang nào không cần thì để trống, không xóa và không đổi tên.",
            "Cột có dấu * bắt buộc khi thêm mới. Phần mềm không đọc trang Hướng dẫn này.",
            "Mã hoặc tên lớp đã có thì được cập nhật theo file. Ô để trống thì giữ giá trị cũ.",
            "Dữ liệu không có trong file thì được giữ nguyên. Nhập file không xóa gì.",
            "Bạn xem trước mọi thay đổi trước khi lưu. Nếu còn một lỗi thì không có gì được lưu.",
        ];
        for (var index = 0; index < notes.Length; index++)
        {
            sheet.Cell(index + 1, 1).Value = notes[index];
        }

        sheet.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);

        var row = notes.Length + 2;
        AddHeader(sheet, row, ["Trang", "Cột", "Ví dụ", "Cách điền"]);
        foreach (var (name, column) in ImportLayout.All.SelectMany(
            item => item.Columns.Select(column => (item.Name, column))))
        {
            row++;
            sheet.Cell(row, 1).Value = name;
            sheet.Cell(row, 2).Value = TitleOf(column);
            sheet.Cell(row, 3).Value = column.Example;
            sheet.Cell(row, 4).Value = column.Choices is null
                ? column.Help
                : $"Chọn: {string.Join(", ", column.Choices)}. {column.Help}";
        }

        sheet.Columns(1, 3).Width = ColumnWidth;
        sheet.Column(4).Width = 90;
    }

    private static void AddSheet(IXLWorksheet sheet, ImportSheet layout)
    {
        AddHeader(sheet, 1, [.. layout.Columns.Select(TitleOf)]);
        sheet.SheetView.FreezeRows(1);
        for (var index = 0; index < layout.Columns.Count; index++)
        {
            var column = layout.Columns[index];
            sheet.Column(index + 1).Width = ColumnWidth;
            var cells = sheet.Range(2, index + 1, ImportLayout.MaxRows + 1, index + 1);
            if (column.Choices is { } choices)
            {
                cells.CreateDataValidation().List($"\"{string.Join(',', choices)}\"", true);
            }
            else if (column.Maximum is { } maximum)
            {
                cells.CreateDataValidation().WholeNumber.Between(1, maximum);
            }
            else
            {
                // Otherwise Excel turns the class 10/1 into a date and the code 01 into 1
                sheet.Column(index + 1).Style.NumberFormat.Format = "@";
            }
        }
    }

    private static void AddHeader(IXLWorksheet sheet, int row, string[] titles)
    {
        for (var index = 0; index < titles.Length; index++)
        {
            var cell = sheet.Cell(row, index + 1);
            cell.Value = titles[index];
            cell.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#E6EFFA"));
        }
    }

    private static string TitleOf(ImportColumn column) => column.IsRequired ? $"{column.Title} *" : column.Title;
}

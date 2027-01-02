using System.Globalization;
using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using SmartTimetable.Domain.Common;

namespace SmartTimetable.Infrastructure.Import;

/// <summary>Reads an Excel file and reports every cell that cannot be understood. Saves nothing.</summary>
public sealed class ImportFileReader(ILogger<ImportFileReader> logger)
{
    public const int MaxFileSize = 5 * 1024 * 1024;

    /// <summary>A small file can unpack to an enormous one. A full import file needs a few megabytes.</summary>
    private const long MaxUnpackedSize = 100 * 1024 * 1024;

    /// <param name="stream">Has to be seekable.</param>
    public ImportReadResult Read(Stream stream)
    {
        if (stream.Length > MaxFileSize)
        {
            return Unreadable("file_too_large");
        }

        try
        {
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            {
                if (archive.GetEntry("xl/vbaProject.bin") is not null)
                {
                    return Unreadable("macros_not_allowed");
                }

                if (archive.Entries.Sum(entry => entry.Length) > MaxUnpackedSize)
                {
                    return Unreadable("file_too_large");
                }
            }

            stream.Position = 0;
            using var book = new XLWorkbook(stream);
            return Read(book);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The libraries throw many kinds of exceptions for files that are damaged or not from Excel
            logger.LogWarning(exception, "An import file could not be read");
            return Unreadable("not_an_excel_file");
        }
    }

    private static ImportReadResult Unreadable(string code) => new(null, [new ImportError(code)]);

    private static ImportReadResult Read(XLWorkbook book)
    {
        var errors = new List<ImportError>();
        var file = new ImportFile(
            ReadSheet(book, ImportLayout.Subjects, errors, row => new SubjectRow(
                row.Number,
                row.Text(ImportColumns.Code),
                row.Text(ImportColumns.Name),
                row.Choice(ImportColumns.Kind, ImportLayout.SubjectKinds),
                row.Choice(ImportColumns.RoomNeed, ImportLayout.RoomNeeds),
                row.Text(ImportColumns.RoomType))),
            ReadSheet(book, ImportLayout.Rooms, errors, row => new RoomRow(
                row.Number, row.Text(ImportColumns.Code), row.Text(ImportColumns.Name), row.Text(ImportColumns.RoomType))),
            ReadSheet(book, ImportLayout.Teachers, errors, row => new TeacherRow(
                row.Number, row.Text(ImportColumns.Code), row.Text(ImportColumns.FullName), row.Text(ImportColumns.SubjectCode))),
            ReadSheet(book, ImportLayout.Classes, errors, row => new ClassRow(
                row.Number,
                row.Text(ImportColumns.ClassName),
                row.WholeNumber(ImportColumns.Grade),
                row.Text(ImportColumns.HomeroomTeacher),
                row.Text(ImportColumns.HomeRoom),
                row.Choice(ImportColumns.Sessions, ImportLayout.Sessions))),
            ReadSheet(book, ImportLayout.Assignments, errors, row => new AssignmentRow(
                row.Number,
                row.Text(ImportColumns.ClassName),
                row.Text(ImportColumns.SubjectCode),
                row.Text(ImportColumns.TeacherCode),
                row.WholeNumber(ImportColumns.LessonsPerWeek),
                row.WholeNumber(ImportColumns.DoublePeriods),
                row.WholeNumber(ImportColumns.MaxPerDay))));
        return new ImportReadResult(file, errors);
    }

    private static List<T> ReadSheet<T>(
        XLWorkbook book, ImportSheet layout, List<ImportError> errors, Func<Row, T> read)
    {
        var rows = new List<T>();
        var sheet = book.Worksheets.FirstOrDefault(item => SearchText.IsSame(item.Name, layout.Name));
        if (sheet is null)
        {
            // A renamed sheet would otherwise be left out without a word
            errors.Add(new ImportError("sheet_missing", layout.Name));
            return rows;
        }

        if (FindColumns(sheet, layout, errors) is not { } columns)
        {
            return rows;
        }

        foreach (var row in sheet.RowsUsed(XLCellsUsedOptions.Contents).Where(row => row.RowNumber() > 1))
        {
            if (columns.Values.All(column => IsEmpty(row.Cell(column))))
            {
                continue;
            }

            if (rows.Count == ImportLayout.MaxRows)
            {
                errors.Add(new ImportError("too_many_rows", layout.Name));
                break;
            }

            rows.Add(read(new Row(row, layout.Name, columns, errors)));
        }

        return rows;
    }

    /// <summary>Finds columns by their title, so people may move them or add their own.</summary>
    private static Dictionary<string, int>? FindColumns(
        IXLWorksheet sheet, ImportSheet layout, List<ImportError> errors)
    {
        var titles = sheet.Row(1).CellsUsed(XLCellsUsedOptions.Contents)
            .Select(cell => (Title: cell.CachedValue.ToString().Trim().TrimEnd('*'), cell.Address.ColumnNumber))
            .ToList();
        var columns = new Dictionary<string, int>();
        foreach (var column in layout.Columns)
        {
            var found = titles.Where(item => SearchText.IsSame(item.Title, column.Title)).ToList();
            if (found.Count == 1)
            {
                columns[column.Title] = found[0].ColumnNumber;
            }
            else
            {
                errors.Add(new ImportError(
                    found.Count == 0 ? "column_missing" : "column_twice", layout.Name, 1, column.Title));
            }
        }

        return columns.Count == layout.Columns.Count ? columns : null;
    }

    private static bool IsEmpty(IXLCell cell) =>
        !cell.HasFormula && (cell.CachedValue.IsBlank
            || (cell.CachedValue.IsText && string.IsNullOrWhiteSpace(cell.CachedValue.GetText())));

    /// <summary>One row. A cell that cannot be understood becomes an error and holds nothing.</summary>
    private sealed class Row(
        IXLRow row, string sheet, Dictionary<string, int> columns, List<ImportError> errors)
    {
        public int Number => row.RowNumber();

        public string? Text(string title)
        {
            if (ValueOf(title) is not { } value)
            {
                return null;
            }

            if (value.IsText)
            {
                return value.GetText().Trim().Normalize(NormalizationForm.FormC);
            }

            // Excel keeps a code such as 101 as a number, and reads the class 10/1 as a date
            return value.IsNumber
                ? value.GetNumber().ToString(CultureInfo.InvariantCulture)
                : Fail(title, value.IsDateTime ? "date" : "text");
        }

        public int? WholeNumber(string title)
        {
            if (ValueOf(title) is not { } value)
            {
                return null;
            }

            if (value.IsNumber && value.GetNumber() is var number
                && number == Math.Truncate(number) && Math.Abs(number) < int.MaxValue)
            {
                return (int)number;
            }

            if (value.IsText && int.TryParse(
                value.GetText(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var typed))
            {
                return typed;
            }

            Fail(title, "whole_number");
            return null;
        }

        public T? Choice<T>(string title, IReadOnlyDictionary<string, T> choices)
            where T : struct
        {
            if (ValueOf(title) is not { } value)
            {
                return null;
            }

            foreach (var (word, meaning) in choices)
            {
                if (SearchText.IsSame(value.ToString(), word))
                {
                    return meaning;
                }
            }

            Fail(title, "choice");
            return null;
        }

        /// <summary>Formulas are never calculated here. Excel has stored their results.</summary>
        private XLCellValue? ValueOf(string title)
        {
            var cell = row.Cell(columns[title]);
            if (IsEmpty(cell))
            {
                return null;
            }

            if (cell.CachedValue.IsError || cell.CachedValue.IsBlank)
            {
                Fail(title, "formula");
                return null;
            }

            return cell.CachedValue;
        }

        private string? Fail(string title, string code)
        {
            errors.Add(new ImportError(code, sheet, Number, title));
            return null;
        }
    }
}

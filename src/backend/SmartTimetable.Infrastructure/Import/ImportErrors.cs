namespace SmartTimetable.Infrastructure.Import;

/// <summary>Collects mistakes. Each cell has at most one, the first that was found.</summary>
internal sealed class ImportErrors
{
    private readonly Dictionary<(string? Sheet, int? Row, string? Column), ImportError> _errors = [];

    public ImportErrors(IEnumerable<ImportError> found)
    {
        foreach (var error in found)
        {
            _errors.TryAdd((error.Sheet, error.Row, error.Column), error);
        }
    }

    /// <param name="code">Nothing when the cell is correct.</param>
    /// <returns>True when the cell is correct.</returns>
    public bool Check(string? code, ImportSheet sheet, int row, string column)
    {
        if (code is not null)
        {
            _errors.TryAdd((sheet.Name, row, column), new ImportError(code, sheet.Name, row, column));
        }

        return code is null;
    }

    /// <summary>In the order of the file.</summary>
    public IReadOnlyList<ImportError> ToList()
    {
        var sheets = ImportLayout.All.Select((sheet, index) => (sheet.Name, index))
            .ToDictionary(item => item.Name, item => item.index);
        var columns = ImportLayout.All
            .SelectMany(sheet => sheet.Columns.Select((column, index) => ((sheet.Name, column.Title), index)))
            .ToDictionary(item => item.Item1, item => item.index);
        return
        [
            .. _errors.Values
                .OrderBy(error => sheets.GetValueOrDefault(error.Sheet ?? "", -1))
                .ThenBy(error => error.Row)
                .ThenBy(error => columns.GetValueOrDefault((error.Sheet ?? "", error.Column ?? ""), -1)),
        ];
    }
}

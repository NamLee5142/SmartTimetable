namespace SmartTimetable.Infrastructure.Import;

/// <summary>One value that changes, in the words of the file. Empty values hold nothing.</summary>
public sealed record ImportValue(string Column, string? Old, string? New);

/// <param name="Row">Empty for a change that follows from another row, such as a new homeroom teacher.</param>
/// <param name="Name">The code or the name by which people know the record.</param>
public sealed record ImportChange(
    string Sheet, int? Row, string Name, bool IsNew, IReadOnlyList<ImportValue> Values);

public sealed record ImportSheetSummary(string Sheet, int Added, int Changed, int Unchanged);

/// <summary>What an import would do. With a single error it does nothing at all.</summary>
public sealed record ImportPlan(
    IReadOnlyList<ImportError> Errors,
    IReadOnlyList<ImportSheetSummary> Sheets,
    IReadOnlyList<ImportChange> Changes);

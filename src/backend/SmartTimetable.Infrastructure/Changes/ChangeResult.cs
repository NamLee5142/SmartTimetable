namespace SmartTimetable.Infrastructure.Changes;

public enum ChangeStatus
{
    Done,
    NotFound,
    Conflict,
    Invalid,
}

/// <summary>What came of a change. The code tells the user interface why it was refused.</summary>
/// <param name="Id">The changed or new record.</param>
/// <param name="Field">The wrong field of an invalid change.</param>
public sealed record ChangeResult(ChangeStatus Status, long Id = 0, string? Code = null, string? Field = null)
{
    /// <summary>Somebody else changed the record in the meantime.</summary>
    public static readonly ChangeResult Outdated = Conflict("changed_by_someone_else");

    public static ChangeResult Done(long id) => new(ChangeStatus.Done, id);

    public static ChangeResult NotFound(string code) => new(ChangeStatus.NotFound, Code: code);

    public static ChangeResult Conflict(string code) => new(ChangeStatus.Conflict, Code: code);

    public static ChangeResult Invalid(string field, string code) =>
        new(ChangeStatus.Invalid, Code: code, Field: field);
}

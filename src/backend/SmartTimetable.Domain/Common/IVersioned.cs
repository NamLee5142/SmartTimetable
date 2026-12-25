namespace SmartTimetable.Domain.Common;

/// <summary>A record whose version grows with every change, so that conflicting edits are detected.</summary>
public interface IVersioned
{
    int RowVersion { get; }
}

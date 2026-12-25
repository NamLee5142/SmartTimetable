using SmartTimetable.Domain.Common;

namespace SmartTimetable.Domain.Settings;

public sealed class ApplicationSetting : IVersioned
{
    public required string Key { get; init; }

    public required string Value { get; set; }

    public long? UpdatedBy { get; set; }

    public required DateTime UpdatedAt { get; set; }

    public int RowVersion { get; private set; } = 1;
}

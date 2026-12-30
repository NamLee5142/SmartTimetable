using SmartTimetable.Domain.Common;

namespace SmartTimetable.Domain.Academic;

public enum RuleType
{
    /// <summary>A timetable must never break it.</summary>
    Hard,

    /// <summary>A wish. The weight says how important it is.</summary>
    Soft,
}

/// <summary>A scheduling rule that the school has set up for one semester.</summary>
public sealed class SchoolRule : IVersioned
{
    public long Id { get; private set; }

    public required long SemesterId { get; init; }

    /// <summary>One of the codes in <see cref="SchoolRuleCatalogue"/>.</summary>
    public required string RuleCode { get; init; }

    public required RuleType RuleType { get; set; }

    /// <summary>The format of <see cref="RuleData"/>, so that a later version can read old data.</summary>
    public required int DataSchemaVersion { get; set; }

    /// <summary>The parameters as JSON.</summary>
    public required string RuleData { get; set; }

    /// <summary>1 to 100 for a wish, empty for a mandatory rule.</summary>
    public int? Weight { get; set; }

    public bool IsActive { get; set; }

    public required long CreatedBy { get; init; }

    public required DateTime CreatedAt { get; init; }

    public int RowVersion { get; private set; } = 1;
}

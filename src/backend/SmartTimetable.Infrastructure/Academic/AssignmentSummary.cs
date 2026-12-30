using SmartTimetable.Domain.Academic;

namespace SmartTimetable.Infrastructure.Academic;

/// <summary>An assignment as the audit log shows it.</summary>
internal sealed record AssignmentSummary(
    long SemesterId,
    long ClassId,
    long SubjectId,
    long TeacherId,
    int LessonsPerWeek,
    int? DoublePeriodCount,
    int? MaxLessonsPerDay,
    bool IsActive)
{
    /// <summary>The settings of the class have to be loaded.</summary>
    public static AssignmentSummary Of(TeachingAssignment assignment) => new(
        assignment.ClassSemester.SemesterId,
        assignment.ClassSemester.ClassId,
        assignment.SubjectId,
        assignment.TeacherId,
        assignment.LessonsPerWeek,
        assignment.DoublePeriodCount,
        assignment.MaxLessonsPerDay,
        assignment.IsActive);
}

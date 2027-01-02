using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Import;

/// <summary>Imports school data and teaching assignments of one semester from an Excel file.</summary>
public sealed class ImportService(SmartTimetableDbContext context, ImportFileReader reader)
{
    /// <summary>Mistakes in the structure of a file. Comparing the rest would only report more that follows.</summary>
    private static readonly HashSet<string> StructureErrors =
        ["sheet_missing", "column_missing", "column_twice", "too_many_rows"];

    /// <summary>Saves nothing.</summary>
    /// <param name="stream">Has to be seekable.</param>
    /// <returns>What the import would do, or nothing for an unknown semester.</returns>
    public async Task<ImportPlan?> PreviewAsync(long semesterId, Stream stream, CancellationToken cancellationToken)
    {
        var semester = await context.Semesters.AsNoTracking()
            .Include(item => item.Sessions)
            .SingleOrDefaultAsync(item => item.Id == semesterId, cancellationToken);
        if (semester is null)
        {
            return null;
        }

        var (file, errors) = reader.Read(stream);
        if (file is null || errors.Any(error => StructureErrors.Contains(error.Code)))
        {
            return new ImportPlan(
                file is null ? errors : [.. errors.Where(error => StructureErrors.Contains(error.Code))], [], []);
        }

        return new ImportPlanner(await LoadAsync(semester, cancellationToken), errors).Plan(file);
    }

    private async Task<SchoolData> LoadAsync(Semester semester, CancellationToken cancellationToken)
    {
        var others = await context.TeachingAssignments.AsNoTracking()
            .Where(item => item.SemesterId != semester.Id
                && item.IsActive
                && item.Subject!.Kind == SubjectKind.Academic)
            .Select(item => new { item.TeacherId, item.SubjectId })
            .Distinct()
            .ToListAsync(cancellationToken);
        return new SchoolData(
            [.. semester.Sessions],
            await context.RoomTypes.AsNoTracking().ToListAsync(cancellationToken),
            await context.Subjects.AsNoTracking().ToListAsync(cancellationToken),
            await context.Rooms.AsNoTracking().ToListAsync(cancellationToken),
            await context.Teachers.AsNoTracking().ToListAsync(cancellationToken),
            await context.Classes.AsNoTracking()
                .Where(item => item.SchoolYearId == semester.SchoolYearId)
                .ToListAsync(cancellationToken),
            await context.ClassSemesters.AsNoTracking()
                .Include(item => item.AllowedSessions)
                .Where(item => item.SemesterId == semester.Id)
                .ToListAsync(cancellationToken),
            await context.TeachingAssignments.AsNoTracking()
                .Where(item => item.SemesterId == semester.Id && item.IsActive)
                .ToListAsync(cancellationToken),
            [.. others.Select(item => (item.TeacherId, item.SubjectId))]);
    }
}

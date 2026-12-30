using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Academic;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class TeachingAssignmentConfiguration : IEntityTypeConfiguration<TeachingAssignment>
{
    public void Configure(EntityTypeBuilder<TeachingAssignment> builder)
    {
        builder.ToTable("teaching_assignments", table =>
        {
            table.HasCheckConstraint("ck_assignments_lessons", "lessons_per_week > 0");
            table.HasCheckConstraint("ck_assignments_double", "double_period_count > 0");
            table.HasCheckConstraint("ck_assignments_max_per_day", "max_lessons_per_day > 0");
            table.HasCheckConstraint("ck_assignments_is_active", "is_active IN (0,1)");
            table.HasCheckConstraint(
                "ck_assignments_double_fits_week",
                "double_period_count IS NULL OR double_period_count * 2 <= lessons_per_week");
            table.HasCheckConstraint(
                "ck_assignments_double_fits_day",
                "double_period_count IS NULL OR max_lessons_per_day IS NULL OR max_lessons_per_day >= 2");
        });
        builder.HasIndex(item => new { item.ClassSemesterId, item.SubjectId }, "ux_assignment_active")
            .IsUnique()
            .HasFilter("is_active = 1");
        builder.HasIndex(item => new { item.SemesterId, item.TeacherId }, "ix_assignment_teacher");

        // Both columns together, so the semester of an assignment always is the semester of its class settings
        builder.HasOne(item => item.ClassSemester).WithMany()
            .HasForeignKey(item => new { item.ClassSemesterId, item.SemesterId })
            .HasPrincipalKey(item => new { item.Id, item.SemesterId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Semester>().WithMany()
            .HasForeignKey(item => item.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(item => item.Subject).WithMany()
            .HasForeignKey(item => item.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Teacher>().WithMany()
            .HasForeignKey(item => item.TeacherId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

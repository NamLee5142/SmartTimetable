using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Academic;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class PinnedLessonConfiguration : IEntityTypeConfiguration<PinnedLesson>
{
    public void Configure(EntityTypeBuilder<PinnedLesson> builder)
    {
        builder.ToTable("pinned_lessons");
        builder.HasIndex(lesson => new { lesson.TeachingAssignmentId, lesson.TimeSlotId }, "ux_pinned_lessons")
            .IsUnique();
        builder.HasOne(lesson => lesson.TeachingAssignment).WithMany()
            .HasForeignKey(lesson => lesson.TeachingAssignmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TimeSlot>().WithMany()
            .HasForeignKey(lesson => lesson.TimeSlotId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Room>().WithMany()
            .HasForeignKey(lesson => lesson.RoomId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

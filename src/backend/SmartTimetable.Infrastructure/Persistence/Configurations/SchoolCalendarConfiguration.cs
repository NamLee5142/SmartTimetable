using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Academic;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class SchoolYearConfiguration : IEntityTypeConfiguration<SchoolYear>
{
    public void Configure(EntityTypeBuilder<SchoolYear> builder)
    {
        builder.ToTable("school_years", table =>
        {
            table.HasCheckConstraint("ck_school_years_is_active", "is_active IN (0,1)");
            table.HasCheckConstraint("ck_school_years_dates", "start_date < end_date");
        });
        builder.HasIndex(year => year.Name, "ux_school_years_name").IsUnique();
        builder.HasMany(year => year.Semesters).WithOne()
            .HasForeignKey(semester => semester.SchoolYearId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SemesterConfiguration : IEntityTypeConfiguration<Semester>
{
    public void Configure(EntityTypeBuilder<Semester> builder)
    {
        builder.ToTable("semesters", table =>
        {
            table.HasCheckConstraint("ck_semesters_dates", "start_date < end_date");
            table.HasCheckConstraint("ck_semesters_fixed_room", "classes_have_fixed_room IN (0,1)");
            table.HasCheckConstraint("ck_semesters_visibility", "timetable_visibility IN ('SCHOOL','RELATED')");
        });
        builder.HasIndex(semester => new { semester.SchoolYearId, semester.Name }, "ux_semesters_name").IsUnique();
        builder.HasMany(semester => semester.Sessions).WithOne()
            .HasForeignKey(session => session.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TeachingSessionConfiguration : IEntityTypeConfiguration<TeachingSession>
{
    public void Configure(EntityTypeBuilder<TeachingSession> builder)
    {
        builder.ToTable("day_sessions", table =>
        {
            table.HasCheckConstraint("ck_day_sessions_day", "day_of_week BETWEEN 1 AND 7");
            table.HasCheckConstraint("ck_day_sessions_session", "session IN ('MORNING','AFTERNOON')");
        });
        builder.HasIndex(
            session => new { session.SemesterId, session.DayOfWeek, session.Session }, "ux_day_sessions").IsUnique();
        builder.HasMany(session => session.Slots).WithOne()
            .HasForeignKey(slot => slot.DaySessionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TimeSlotConfiguration : IEntityTypeConfiguration<TimeSlot>
{
    public void Configure(EntityTypeBuilder<TimeSlot> builder)
    {
        builder.ToTable("time_slots", table =>
        {
            table.HasCheckConstraint("ck_time_slots_period", "period_index BETWEEN 1 AND 6");
            table.HasCheckConstraint("ck_time_slots_times", "start_time < end_time");
        });
        builder.HasIndex(slot => new { slot.DaySessionId, slot.PeriodIndex }, "ux_time_slots").IsUnique();
    }
}

using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Domain.Common;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Domain.Settings;

namespace SmartTimetable.Infrastructure.Persistence;

public sealed partial class SmartTimetableDbContext(DbContextOptions<SmartTimetableDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<SchoolYear> SchoolYears => Set<SchoolYear>();

    public DbSet<Semester> Semesters => Set<Semester>();

    public DbSet<RoomType> RoomTypes => Set<RoomType>();

    public DbSet<Room> Rooms => Set<Room>();

    public DbSet<Subject> Subjects => Set<Subject>();

    public DbSet<Teacher> Teachers => Set<Teacher>();

    public DbSet<SchoolClass> Classes => Set<SchoolClass>();

    public DbSet<ClassSemester> ClassSemesters => Set<ClassSemester>();

    public DbSet<TeachingAssignment> TeachingAssignments => Set<TeachingAssignment>();

    public DbSet<PinnedLesson> PinnedLessons => Set<PinnedLesson>();

    public DbSet<SchoolRule> SchoolRules => Set<SchoolRule>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        IncreaseVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        IncreaseVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<TimeOnly>().HaveConversion<TimeOfDayConverter>();
        configurationBuilder.Properties<Session>().HaveConversion<EnumCodeConverter<Session>>();
        configurationBuilder.Properties<TimetableVisibility>()
            .HaveConversion<EnumCodeConverter<TimetableVisibility>>();
        configurationBuilder.Properties<SubjectKind>().HaveConversion<EnumCodeConverter<SubjectKind>>();
        configurationBuilder.Properties<RoomNeed>().HaveConversion<EnumCodeConverter<RoomNeed>>();
        configurationBuilder.Properties<RuleType>().HaveConversion<EnumCodeConverter<RuleType>>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SmartTimetableDbContext).Assembly);

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }

            if (typeof(IVersioned).IsAssignableFrom(entity.ClrType))
            {
                entity.FindProperty(nameof(IVersioned.RowVersion))!.IsConcurrencyToken = true;
            }
        }
    }

    private void IncreaseVersions()
    {
        foreach (var entry in ChangeTracker.Entries<IVersioned>())
        {
            if (entry.State == EntityState.Modified)
            {
                var version = entry.Property(item => item.RowVersion);
                version.CurrentValue = version.OriginalValue + 1;
            }
        }
    }

    private static string ToSnakeCase(string name) =>
        WordStart().Replace(name, "_$0").ToLowerInvariant();

    [GeneratedRegex("(?<!^)[A-Z]")]
    private static partial Regex WordStart();
}

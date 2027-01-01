using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Academic;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
{
    public void Configure(EntityTypeBuilder<RoomType> builder)
    {
        builder.ToTable("room_types");
        builder.HasIndex(type => type.Name, "ux_room_types_name").IsUnique();
    }
}

internal sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("rooms", table => table.HasCheckConstraint("ck_rooms_is_active", "is_active IN (0,1)"));
        builder.HasIndex(room => room.Code, "ux_rooms_code").IsUnique();
        builder.HasOne<RoomType>().WithMany()
            .HasForeignKey(room => room.RoomTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SubjectConfiguration : IEntityTypeConfiguration<Subject>
{
    public void Configure(EntityTypeBuilder<Subject> builder)
    {
        builder.ToTable("subjects", table =>
        {
            table.HasCheckConstraint("ck_subjects_kind", "kind IN ('ACADEMIC','ACTIVITY')");
            table.HasCheckConstraint("ck_subjects_room_need", "room_need IN ('STANDARD','SPECIAL','NONE')");
            table.HasCheckConstraint(
                "ck_subjects_room_type", "(room_need = 'SPECIAL') = (room_type_id IS NOT NULL)");
            table.HasCheckConstraint("ck_subjects_is_active", "is_active IN (0,1)");
        });
        builder.HasIndex(subject => subject.Code, "ux_subjects_code").IsUnique();
        builder.HasOne<RoomType>().WithMany()
            .HasForeignKey(subject => subject.RoomTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // The school may rename these. Editing them here would undo that in existing databases.
        builder.HasData(
            new Subject
            {
                Id = 1,
                Code = "CHAOCO",
                Name = "Chào cờ",
                Kind = SubjectKind.Activity,
                RoomNeed = RoomNeed.None,
            },
            new Subject
            {
                Id = 2,
                Code = "SHL",
                Name = "Sinh hoạt lớp",
                Kind = SubjectKind.Activity,
                RoomNeed = RoomNeed.Standard,
            });
    }
}

internal sealed class TeacherConfiguration : IEntityTypeConfiguration<Teacher>
{
    public void Configure(EntityTypeBuilder<Teacher> builder)
    {
        builder.ToTable(
            "teachers", table => table.HasCheckConstraint("ck_teachers_is_active", "is_active IN (0,1)"));
        builder.HasIndex(teacher => teacher.Code, "ux_teachers_code").IsUnique();
        builder.HasIndex(teacher => teacher.SubjectId, "ix_teachers_subject");
        builder.HasIndex(teacher => teacher.UserId, "ux_teachers_user").IsUnique();
        builder.HasOne<Subject>().WithMany()
            .HasForeignKey(teacher => teacher.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(teacher => teacher.User).WithOne()
            .HasForeignKey<Teacher>(teacher => teacher.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SchoolClassConfiguration : IEntityTypeConfiguration<SchoolClass>
{
    public void Configure(EntityTypeBuilder<SchoolClass> builder)
    {
        builder.ToTable(
            "classes", table => table.HasCheckConstraint("ck_classes_is_active", "is_active IN (0,1)"));
        builder.HasIndex(item => new { item.SchoolYearId, item.Name }, "ux_classes_name").IsUnique();
        builder.HasOne<SchoolYear>().WithMany()
            .HasForeignKey(item => item.SchoolYearId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClassSemesterConfiguration : IEntityTypeConfiguration<ClassSemester>
{
    public void Configure(EntityTypeBuilder<ClassSemester> builder)
    {
        builder.ToTable("class_semesters");
        builder.HasIndex(item => new { item.ClassId, item.SemesterId }, "ux_class_semesters").IsUnique();
        builder.HasIndex(item => new { item.SemesterId, item.HomeroomTeacherId }, "ux_class_semesters_teacher")
            .IsUnique();

        // Lets assignments point to a class and its semester together
        builder.HasAlternateKey(item => new { item.Id, item.SemesterId });

        builder.HasOne<SchoolClass>().WithMany()
            .HasForeignKey(item => item.ClassId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Semester>().WithMany()
            .HasForeignKey(item => item.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Teacher>().WithMany()
            .HasForeignKey(item => item.HomeroomTeacherId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Room>().WithMany()
            .HasForeignKey(item => item.HomeRoomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(item => item.AllowedSessions).WithMany().UsingEntity(
            "class_allowed_sessions",
            right => right.HasOne(typeof(TeachingSession)).WithMany()
                .HasForeignKey("DaySessionId").OnDelete(DeleteBehavior.Restrict),
            left => left.HasOne(typeof(ClassSemester)).WithMany()
                .HasForeignKey("ClassSemesterId").OnDelete(DeleteBehavior.Restrict),
            join => join.HasKey("ClassSemesterId", "DaySessionId"));
    }
}

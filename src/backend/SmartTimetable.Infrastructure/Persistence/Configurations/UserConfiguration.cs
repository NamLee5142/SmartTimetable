using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Identity;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint("ck_users_must_change_password", "must_change_password IN (0,1)");
            table.HasCheckConstraint("ck_users_is_active", "is_active IN (0,1)");
        });
        builder.HasIndex(user => user.UsernameNormalized, "ux_users_username").IsUnique();

        builder.HasMany(user => user.Roles).WithMany().UsingEntity(
            "user_roles",
            right => right.HasOne(typeof(Role)).WithMany().HasForeignKey("RoleId").OnDelete(DeleteBehavior.Restrict),
            left => left.HasOne(typeof(User)).WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Restrict),
            join => join.HasKey("UserId", "RoleId"));
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Identity;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles");
        builder.HasIndex(role => role.Code, "ux_roles_code").IsUnique();
        builder.HasData(IdentitySeed.Roles);

        builder.HasMany(role => role.Permissions).WithMany().UsingEntity(
            "role_permissions",
            right => right.HasOne(typeof(Permission)).WithMany()
                .HasForeignKey("PermissionId").OnDelete(DeleteBehavior.Restrict),
            left => left.HasOne(typeof(Role)).WithMany().HasForeignKey("RoleId").OnDelete(DeleteBehavior.Restrict),
            join =>
            {
                join.HasKey("RoleId", "PermissionId");
                join.HasData(IdentitySeed.RolePermissions);
            });
    }
}

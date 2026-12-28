using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Identity;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("permissions");
        builder.HasIndex(permission => permission.Code, "ux_permissions_code").IsUnique();
        builder.HasData(IdentitySeed.Permissions);
    }
}

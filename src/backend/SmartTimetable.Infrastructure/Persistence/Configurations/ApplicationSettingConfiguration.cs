using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Domain.Settings;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationSettingConfiguration : IEntityTypeConfiguration<ApplicationSetting>
{
    public void Configure(EntityTypeBuilder<ApplicationSetting> builder)
    {
        builder.ToTable("application_settings");
        builder.HasKey(setting => setting.Key);
        builder.HasOne<User>().WithMany()
            .HasForeignKey(setting => setting.UpdatedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

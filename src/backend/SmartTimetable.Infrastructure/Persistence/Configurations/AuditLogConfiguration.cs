using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Auditing;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");
        builder.HasIndex(log => new { log.EntityType, log.EntityId }, "ix_audit_entity");
        builder.HasIndex(log => log.OccurredAt, "ix_audit_time");
    }
}

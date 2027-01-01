using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;

namespace SmartTimetable.Infrastructure.Persistence.Configurations;

internal sealed class SchoolRuleConfiguration : IEntityTypeConfiguration<SchoolRule>
{
    public void Configure(EntityTypeBuilder<SchoolRule> builder)
    {
        builder.ToTable("school_rules", table =>
        {
            table.HasCheckConstraint("ck_school_rules_type", "rule_type IN ('HARD','SOFT')");
            table.HasCheckConstraint("ck_school_rules_weight", "weight BETWEEN 1 AND 100");
            table.HasCheckConstraint("ck_school_rules_soft_weight", "(rule_type = 'SOFT') = (weight IS NOT NULL)");
            table.HasCheckConstraint("ck_school_rules_is_active", "is_active IN (0,1)");
        });
        builder.HasIndex(rule => new { rule.SemesterId, rule.RuleCode }, "ux_school_rule_active")
            .IsUnique()
            .HasFilter("is_active = 1");
        builder.HasOne<Semester>().WithMany()
            .HasForeignKey(rule => rule.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany()
            .HasForeignKey(rule => rule.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

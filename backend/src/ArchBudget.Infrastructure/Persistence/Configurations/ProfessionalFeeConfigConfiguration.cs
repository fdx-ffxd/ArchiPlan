using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class ProfessionalFeeConfigConfiguration : IEntityTypeConfiguration<ProfessionalFeeConfig>
{
    public void Configure(EntityTypeBuilder<ProfessionalFeeConfig> builder)
    {
        builder.ToTable("professional_fee_configs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.BudgetVersionId).HasColumnName("budget_version_id").IsRequired();
        builder.Property(x => x.FeeMode).HasColumnName("fee_mode").HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.FeeBase).HasColumnName("fee_base").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.FeeValue).HasColumnName("fee_value").IsRequired();
        builder.Property(x => x.PensionContributionMode).HasColumnName("pension_contribution_mode").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.PensionContributionValue).HasColumnName("pension_contribution_value").IsRequired();
        builder.Property(x => x.CollegeContributionMode).HasColumnName("college_contribution_mode").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.CollegeContributionValue).HasColumnName("college_contribution_value").IsRequired();
        builder.Property(x => x.ClientGlobalIndirectLabel).HasColumnName("client_global_indirect_label").HasMaxLength(256).IsRequired();
        builder.Property(x => x.ShowFeesAndContributionsInClientView).HasColumnName("show_fees_and_contributions_in_client_view").IsRequired();
        builder.Property(x => x.CalculatedFeesPrimary).HasColumnName("calculated_fees_primary").IsRequired();
        builder.Property(x => x.CalculatedFeesSecondary).HasColumnName("calculated_fees_secondary").IsRequired();
        builder.Property(x => x.CalculatedPensionPrimary).HasColumnName("calculated_pension_primary").IsRequired();
        builder.Property(x => x.CalculatedPensionSecondary).HasColumnName("calculated_pension_secondary").IsRequired();
        builder.Property(x => x.CalculatedCollegePrimary).HasColumnName("calculated_college_primary").IsRequired();
        builder.Property(x => x.CalculatedCollegeSecondary).HasColumnName("calculated_college_secondary").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => x.BudgetVersionId).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

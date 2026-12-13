using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class BudgetVersionConfiguration : IEntityTypeConfiguration<BudgetVersion>
{
    public void Configure(EntityTypeBuilder<BudgetVersion> builder)
    {
        builder.ToTable("budget_versions");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.ProjectId).HasColumnName("project_id").IsRequired();
        builder.Property(x => x.VersionNumber).HasColumnName("version_number").IsRequired();
        builder.Property(x => x.VersionCode).HasColumnName("version_code").HasMaxLength(24).IsRequired();
        builder.Property(x => x.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.BaseVersionId).HasColumnName("base_version_id");
        builder.Property(x => x.IssuedAtUtc).HasColumnName("issued_at_utc");
        builder.Property(x => x.BaseCurrencyCode).HasColumnName("base_currency_code").HasMaxLength(3).IsRequired();
        builder.Property(x => x.SecondaryCurrencyCode).HasColumnName("secondary_currency_code").HasMaxLength(3).IsRequired();
        builder.Property(x => x.ExchangeRateId).HasColumnName("exchange_rate_id");
        builder.Property(x => x.AppliedExchangeRateValue).HasColumnName("applied_exchange_rate_value").HasRatePrecision().IsRequired();
        builder.Property(x => x.AppliedExchangeRateDate).HasColumnName("applied_exchange_rate_date").IsRequired();
        builder.Property(x => x.AppliedExchangeRateType).HasColumnName("applied_exchange_rate_type").HasMaxLength(32).IsRequired();
        builder.Property(x => x.AppliedExchangeRateSourceNote).HasColumnName("applied_exchange_rate_source_note").HasMaxLength(256);
        builder.Property(x => x.MaterialsDirectTotal).HasColumnName("materials_direct_total").IsRequired();
        builder.Property(x => x.LaborDirectTotal).HasColumnName("labor_direct_total").IsRequired();
        builder.Property(x => x.EquipmentDirectTotal).HasColumnName("equipment_direct_total").IsRequired();
        builder.Property(x => x.SubcontractDirectTotal).HasColumnName("subcontract_direct_total").IsRequired();
        builder.Property(x => x.DirectTotal).HasColumnName("direct_total").IsRequired();
        builder.Property(x => x.DirectTotalSecondary).HasColumnName("direct_total_secondary").IsRequired();
        builder.Property(x => x.IndirectTotalPrimary).HasColumnName("indirect_total_primary").IsRequired();
        builder.Property(x => x.IndirectTotalSecondary).HasColumnName("indirect_total_secondary").IsRequired();
        builder.Property(x => x.GrandTotalPrimary).HasColumnName("grand_total_primary").IsRequired();
        builder.Property(x => x.GrandTotalSecondary).HasColumnName("grand_total_secondary").IsRequired();
        builder.Property(x => x.WorkdayHours).HasColumnName("workday_hours").HasPrecision(18, 4).HasColumnType("numeric(18,4)").HasDefaultValue(BudgetVersion.DefaultWorkdayHours).IsRequired();
        builder.Property(x => x.IncludeSaturdays).HasColumnName("include_saturdays").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.ProjectStartDate).HasColumnName("project_start_date");
        builder.Property(x => x.FrozenHashSha256).HasColumnName("frozen_hash_sha256").HasMaxLength(64);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasOne(x => x.ExchangeRate)
            .WithMany()
            .HasForeignKey(x => x.ExchangeRateId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(x => x.Chapters)
            .WithOne(x => x.BudgetVersion)
            .HasForeignKey(x => x.BudgetVersionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.IndirectCostItems)
            .WithOne(x => x.BudgetVersion)
            .HasForeignKey(x => x.BudgetVersionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ProfessionalFeeConfig)
            .WithOne(x => x.BudgetVersion)
            .HasForeignKey<ProfessionalFeeConfig>(x => x.BudgetVersionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ProjectId, x.VersionCode }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

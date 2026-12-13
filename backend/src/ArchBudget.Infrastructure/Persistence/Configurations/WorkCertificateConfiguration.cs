using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class WorkCertificateConfiguration : IEntityTypeConfiguration<WorkCertificate>
{
    public void Configure(EntityTypeBuilder<WorkCertificate> builder)
    {
        builder.ToTable("work_certificates");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.ProjectId).HasColumnName("project_id").IsRequired();
        builder.Property(x => x.BudgetVersionId).HasColumnName("budget_version_id").IsRequired();
        builder.Property(x => x.SequenceNumber).HasColumnName("sequence_number").IsRequired();
        builder.Property(x => x.CertificateNumber).HasColumnName("certificate_number").HasMaxLength(24).IsRequired();
        builder.Property(x => x.PeriodStart).HasColumnName("period_start").IsRequired();
        builder.Property(x => x.PeriodEnd).HasColumnName("period_end").IsRequired();
        builder.Property(x => x.IssueDate).HasColumnName("issue_date").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(24).IsRequired();

        builder.Property(x => x.BaseCurrencyCode).HasColumnName("base_currency_code").HasMaxLength(3).IsRequired();
        builder.Property(x => x.SecondaryCurrencyCode).HasColumnName("secondary_currency_code").HasMaxLength(3).IsRequired();
        builder.Property(x => x.AppliedExchangeRateValue).HasColumnName("applied_exchange_rate_value").HasRatePrecision().IsRequired();
        builder.Property(x => x.AppliedExchangeRateDate).HasColumnName("applied_exchange_rate_date").IsRequired();
        builder.Property(x => x.AppliedExchangeRateType).HasColumnName("applied_exchange_rate_type").HasMaxLength(32).IsRequired();

        builder.Property(x => x.IndexType).HasColumnName("index_type").HasMaxLength(16);
        builder.Property(x => x.BaseIndexPeriodCode).HasColumnName("base_index_period_code").HasMaxLength(16);
        builder.Property(x => x.CertIndexPeriodCode).HasColumnName("cert_index_period_code").HasMaxLength(16);
        builder.Property(x => x.IndexAdjustmentFactor).HasColumnName("index_adjustment_factor").HasRatePrecision().IsRequired();

        builder.Property(x => x.RetentionFundPercent).HasColumnName("retention_fund_percent").IsRequired();
        builder.Property(x => x.AdvanceDeductionPercent).HasColumnName("advance_deduction_percent").IsRequired();
        builder.Property(x => x.ApplyProportionalIndirects).HasColumnName("apply_proportional_indirects").IsRequired();
        builder.Property(x => x.ApplyProportionalFees).HasColumnName("apply_proportional_fees").IsRequired();
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);

        builder.Property(x => x.DirectCurrentPeriodAmount).HasColumnName("direct_current_period_amount").IsRequired();
        builder.Property(x => x.DirectAccumulatedAmount).HasColumnName("direct_accumulated_amount").IsRequired();
        builder.Property(x => x.ProportionalIndirectsAmount).HasColumnName("proportional_indirects_amount").IsRequired();
        builder.Property(x => x.ProportionalFeesAmount).HasColumnName("proportional_fees_amount").IsRequired();
        builder.Property(x => x.SubtotalBeforeAdjustment).HasColumnName("subtotal_before_adjustment").IsRequired();
        builder.Property(x => x.IndexAdjustmentAmount).HasColumnName("index_adjustment_amount").IsRequired();
        builder.Property(x => x.GrossCurrentPeriodAmount).HasColumnName("gross_current_period_amount").IsRequired();
        builder.Property(x => x.RetentionFundAmount).HasColumnName("retention_fund_amount").IsRequired();
        builder.Property(x => x.AdvanceDeductionAmount).HasColumnName("advance_deduction_amount").IsRequired();
        builder.Property(x => x.NetPayablePrimary).HasColumnName("net_payable_primary").IsRequired();
        builder.Property(x => x.NetPayableSecondary).HasColumnName("net_payable_secondary").IsRequired();
        builder.Property(x => x.OverallPreviousPercent).HasColumnName("overall_previous_percent").IsRequired();
        builder.Property(x => x.OverallCurrentPercent).HasColumnName("overall_current_percent").IsRequired();
        builder.Property(x => x.OverallAccumulatedPercent).HasColumnName("overall_accumulated_percent").IsRequired();

        builder.Property(x => x.FrozenHashSha256).HasColumnName("frozen_hash_sha256").HasMaxLength(64);
        builder.Property(x => x.IssuedAtUtc).HasColumnName("issued_at_utc");
        builder.Property(x => x.VoidedAtUtc).HasColumnName("voided_at_utc");
        builder.Property(x => x.VoidReason).HasColumnName("void_reason").HasMaxLength(256);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasMany(x => x.Lines)
            .WithOne(x => x.WorkCertificate)
            .HasForeignKey(x => x.WorkCertificateId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ProjectId, x.CertificateNumber }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

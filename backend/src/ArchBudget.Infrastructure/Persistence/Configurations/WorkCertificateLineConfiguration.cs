using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class WorkCertificateLineConfiguration : IEntityTypeConfiguration<WorkCertificateLine>
{
    public void Configure(EntityTypeBuilder<WorkCertificateLine> builder)
    {
        builder.ToTable("work_certificate_lines");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.WorkCertificateId).HasColumnName("work_certificate_id").IsRequired();
        builder.Property(x => x.ProjectItemId).HasColumnName("project_item_id").IsRequired();
        builder.Property(x => x.ItemCode).HasColumnName("item_code").HasMaxLength(32).IsRequired();
        builder.Property(x => x.ItemName).HasColumnName("item_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(32).IsRequired();
        builder.Property(x => x.SourceVersionCode).HasColumnName("source_version_code").HasMaxLength(24).IsRequired();
        builder.Property(x => x.ContractQuantity).HasColumnName("contract_quantity").IsRequired();
        builder.Property(x => x.UnitPriceSnapshot).HasColumnName("unit_price_snapshot").IsRequired();
        builder.Property(x => x.PreviousCertifiedQuantity).HasColumnName("previous_certified_quantity").IsRequired();
        builder.Property(x => x.CurrentPeriodQuantity).HasColumnName("current_period_quantity").IsRequired();
        builder.Property(x => x.AccumulatedQuantity).HasColumnName("accumulated_quantity").IsRequired();
        builder.Property(x => x.PreviousPercentage).HasColumnName("previous_percentage").IsRequired();
        builder.Property(x => x.CurrentPercentage).HasColumnName("current_percentage").IsRequired();
        builder.Property(x => x.AccumulatedPercentage).HasColumnName("accumulated_percentage").IsRequired();
        builder.Property(x => x.CurrentPeriodAmount).HasColumnName("current_period_amount").IsRequired();
        builder.Property(x => x.AccumulatedAmount).HasColumnName("accumulated_amount").IsRequired();

        builder.HasIndex(x => new { x.WorkCertificateId, x.ProjectItemId }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

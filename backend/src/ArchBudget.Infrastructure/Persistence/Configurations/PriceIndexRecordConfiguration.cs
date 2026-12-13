using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class PriceIndexRecordConfiguration : IEntityTypeConfiguration<PriceIndexRecord>
{
    public void Configure(EntityTypeBuilder<PriceIndexRecord> builder)
    {
        builder.ToTable("price_index_records");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.IndexType).HasColumnName("index_type").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.PeriodYear).HasColumnName("period_year").IsRequired();
        builder.Property(x => x.PeriodMonth).HasColumnName("period_month").IsRequired();
        builder.Property(x => x.IndexValue).HasColumnName("index_value").HasRatePrecision().IsRequired();
        builder.Property(x => x.MonthlyVariationPercent).HasColumnName("monthly_variation_percent").IsRequired();
        builder.Property(x => x.Source).HasColumnName("source").HasMaxLength(128).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.Ignore(x => x.PeriodCode);

        builder.HasIndex(x => new { x.TenantId, x.IndexType, x.PeriodYear, x.PeriodMonth })
            .IsUnique();
        builder.HasIndex(x => new { x.IndexType, x.PeriodYear, x.PeriodMonth });
    }
}

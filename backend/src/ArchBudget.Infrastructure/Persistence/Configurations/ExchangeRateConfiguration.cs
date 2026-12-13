using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> builder)
    {
        builder.ToTable("exchange_rates");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.BaseCurrency).HasColumnName("base_currency").HasMaxLength(3).IsRequired();
        builder.Property(x => x.QuoteCurrency).HasColumnName("quote_currency").HasMaxLength(3).IsRequired();
        builder.Property(x => x.EffectiveDate).HasColumnName("effective_date").IsRequired();
        builder.Property(x => x.Rate).HasColumnName("rate").HasRatePrecision().IsRequired();
        builder.Property(x => x.RateType).HasColumnName("rate_type").HasMaxLength(32).IsRequired();
        builder.Property(x => x.SourceNote).HasColumnName("source_note").HasMaxLength(256);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => new { x.TenantId, x.BaseCurrency, x.QuoteCurrency, x.EffectiveDate, x.RateType })
            .IsUnique();
        builder.HasIndex(x => x.EffectiveDate);
    }
}

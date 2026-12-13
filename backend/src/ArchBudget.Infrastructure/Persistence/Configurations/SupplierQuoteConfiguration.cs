using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class SupplierQuoteConfiguration : IEntityTypeConfiguration<SupplierQuote>
{
    public void Configure(EntityTypeBuilder<SupplierQuote> builder)
    {
        builder.ToTable("supplier_quotes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.SupplierId).HasColumnName("supplier_id").IsRequired();
        builder.Property(x => x.ResourceCode).HasColumnName("resource_code").HasMaxLength(32).IsRequired();
        builder.Property(x => x.ResourceName).HasColumnName("resource_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        builder.Property(x => x.UnitPrice).HasColumnName("unit_price").IsRequired();
        builder.Property(x => x.QuoteDate).HasColumnName("quote_date").IsRequired();
        builder.Property(x => x.ValidUntilDate).HasColumnName("valid_until_date");
        builder.Property(x => x.PaymentTerms).HasColumnName("payment_terms").HasMaxLength(200);
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => new { x.TenantId, x.ResourceCode });
        builder.HasIndex(x => x.SupplierId);
    }
}

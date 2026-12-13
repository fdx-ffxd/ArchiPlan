using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class CatalogResourceConfiguration : IEntityTypeConfiguration<CatalogResource>
{
    public void Configure(EntityTypeBuilder<CatalogResource> builder)
    {
        builder.ToTable("catalog_resources");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(24).IsRequired();
        builder.Property(x => x.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(250).IsRequired();
        builder.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        builder.Property(x => x.UnitPrice).HasColumnName("unit_price").IsRequired();
        builder.Property(x => x.EffectiveDate).HasColumnName("effective_date").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Code });
        builder.HasIndex(x => x.Code);
    }
}

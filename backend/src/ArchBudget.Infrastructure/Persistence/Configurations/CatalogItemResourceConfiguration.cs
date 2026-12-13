using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class CatalogItemResourceConfiguration : IEntityTypeConfiguration<CatalogItemResource>
{
    public void Configure(EntityTypeBuilder<CatalogItemResource> builder)
    {
        builder.ToTable("catalog_item_resources");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.CatalogItemId).HasColumnName("catalog_item_id").IsRequired();
        builder.Property(x => x.CatalogResourceId).HasColumnName("catalog_resource_id").IsRequired();
        builder.Property(x => x.Yield).HasColumnName("yield").HasRatePrecision().IsRequired();
        builder.Property(x => x.WastePercentage).HasColumnName("waste_percentage").IsRequired();

        builder.HasOne(x => x.CatalogResource)
            .WithMany()
            .HasForeignKey(x => x.CatalogResourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CatalogItemId, x.CatalogResourceId }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class IndirectCostItemConfiguration : IEntityTypeConfiguration<IndirectCostItem>
{
    public void Configure(EntityTypeBuilder<IndirectCostItem> builder)
    {
        builder.ToTable("indirect_cost_items");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.BudgetVersionId).HasColumnName("budget_version_id").IsRequired();
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(16).IsRequired();
        builder.Property(x => x.Category).HasColumnName("category").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(256).IsRequired();
        builder.Property(x => x.CalculationMode).HasColumnName("calculation_mode").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Value).HasColumnName("value").IsRequired();
        builder.Property(x => x.ApplicationOrder).HasColumnName("application_order").IsRequired();
        builder.Property(x => x.CalculatedAmountPrimary).HasColumnName("calculated_amount_primary").IsRequired();
        builder.Property(x => x.CalculatedAmountSecondary).HasColumnName("calculated_amount_secondary").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => new { x.BudgetVersionId, x.Code }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

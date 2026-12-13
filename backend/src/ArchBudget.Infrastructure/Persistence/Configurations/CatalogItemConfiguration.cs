using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class CatalogItemConfiguration : IEntityTypeConfiguration<CatalogItem>
{
    public void Configure(EntityTypeBuilder<CatalogItem> builder)
    {
        builder.ToTable("catalog_items");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.SubChapterId).HasColumnName("subchapter_id").IsRequired();
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(24).IsRequired();
        builder.Property(x => x.SourceReferenceCode).HasColumnName("source_reference_code").HasMaxLength(32);
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(250).IsRequired();
        builder.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(32).IsRequired();
        builder.Property(x => x.TechnicalDescription).HasColumnName("technical_description").HasMaxLength(2000).IsRequired();
        builder.Property(x => x.LaborTrade).HasColumnName("labor_trade").HasMaxLength(40).HasDefaultValue(LaborTradeCatalog.DefaultCode).IsRequired();
        builder.Property(x => x.CrewComposition).HasColumnName("crew_composition").HasMaxLength(200).HasDefaultValue("").IsRequired();
        builder.Property(x => x.StandardLaborHoursPerUnit).HasColumnName("standard_labor_hours_per_unit").HasRatePrecision().HasDefaultValue(0.000000m).IsRequired();
        builder.Property(x => x.OfficialHoursPerUnit).HasColumnName("official_hours_per_unit").HasRatePrecision().HasDefaultValue(0.000000m).IsRequired();
        builder.Property(x => x.HelperHoursPerUnit).HasColumnName("helper_hours_per_unit").HasRatePrecision().HasDefaultValue(0.000000m).IsRequired();
        builder.Property(x => x.DefaultOfficials).HasColumnName("default_officials").HasDefaultValue(CatalogItem.DefaultOfficialsCount).IsRequired();
        builder.Property(x => x.DefaultHelpers).HasColumnName("default_helpers").HasDefaultValue(CatalogItem.DefaultHelpersCount).IsRequired();
        builder.Property(x => x.RecommendedMaxCrews).HasColumnName("recommended_max_crews").HasDefaultValue(CatalogItem.DefaultRecommendedMaxCrews).IsRequired();
        builder.Property(x => x.TechnicalLagDays).HasColumnName("technical_lag_days").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.ProductivitySourceReference).HasColumnName("productivity_source_reference").HasMaxLength(200).HasDefaultValue("").IsRequired();
        builder.Property(x => x.LaborConditioningFactor).HasColumnName("labor_conditioning_factor").HasRatePrecision().HasDefaultValue(CatalogItem.DefaultLaborConditioningFactor).IsRequired();
        builder.Property(x => x.LaborConditioningNotes).HasColumnName("labor_conditioning_notes").HasMaxLength(1000).HasDefaultValue("").IsRequired();
        builder.Property(x => x.RequiredEquipmentNotes).HasColumnName("required_equipment_notes").HasMaxLength(1000).HasDefaultValue("").IsRequired();
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").IsRequired();
        builder.Ignore(x => x.EffectiveLaborHoursPerUnit);

        builder.HasMany(x => x.ItemResources)
            .WithOne(x => x.CatalogItem)
            .HasForeignKey(x => x.CatalogItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.SubChapterId, x.Code }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

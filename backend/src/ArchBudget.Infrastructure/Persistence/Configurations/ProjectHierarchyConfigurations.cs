using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class ProjectHierarchyConfigurations
    : IEntityTypeConfiguration<ProjectChapter>,
      IEntityTypeConfiguration<ProjectSubChapter>,
      IEntityTypeConfiguration<ProjectItem>,
      IEntityTypeConfiguration<ProjectItemResource>
{
    public void Configure(EntityTypeBuilder<ProjectChapter> builder)
    {
        builder.ToTable("project_chapters");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.BudgetVersionId).HasColumnName("budget_version_id").IsRequired();
        builder.Property(x => x.SourceCatalogChapterId).HasColumnName("source_catalog_chapter_id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(16).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(1000);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").IsRequired();
        builder.Property(x => x.DirectTotal).HasColumnName("direct_total").IsRequired();

        builder.HasMany(x => x.SubChapters)
            .WithOne(x => x.ProjectChapter)
            .HasForeignKey(x => x.ProjectChapterId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.BudgetVersionId, x.Code }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }

    public void Configure(EntityTypeBuilder<ProjectSubChapter> builder)
    {
        builder.ToTable("project_subchapters");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.ProjectChapterId).HasColumnName("project_chapter_id").IsRequired();
        builder.Property(x => x.SourceCatalogSubChapterId).HasColumnName("source_catalog_subchapter_id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(20).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(1000);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").IsRequired();
        builder.Property(x => x.DirectTotal).HasColumnName("direct_total").IsRequired();

        builder.HasMany(x => x.Items)
            .WithOne(x => x.ProjectSubChapter)
            .HasForeignKey(x => x.ProjectSubChapterId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ProjectChapterId, x.Code }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }

    public void Configure(EntityTypeBuilder<ProjectItem> builder)
    {
        builder.ToTable("project_items");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.ProjectSubChapterId).HasColumnName("project_subchapter_id").IsRequired();
        builder.Property(x => x.SourceCatalogItemId).HasColumnName("source_catalog_item_id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(24).IsRequired();
        builder.Property(x => x.SourceReferenceCode).HasColumnName("source_reference_code").HasMaxLength(32);
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(250).IsRequired();
        builder.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(32).IsRequired();
        builder.Property(x => x.Quantity).HasColumnName("quantity").IsRequired();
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
        builder.Property(x => x.MaterialsUnitCost).HasColumnName("materials_unit_cost").IsRequired();
        builder.Property(x => x.LaborUnitCost).HasColumnName("labor_unit_cost").IsRequired();
        builder.Property(x => x.EquipmentUnitCost).HasColumnName("equipment_unit_cost").IsRequired();
        builder.Property(x => x.SubcontractUnitCost).HasColumnName("subcontract_unit_cost").IsRequired();
        builder.Property(x => x.DirectUnitCost).HasColumnName("direct_unit_cost").IsRequired();
        builder.Property(x => x.DirectTotal).HasColumnName("direct_total").IsRequired();
        builder.Ignore(x => x.EffectiveLaborHoursPerUnit);

        builder.HasMany(x => x.Resources)
            .WithOne(x => x.ProjectItem)
            .HasForeignKey(x => x.ProjectItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ProjectSubChapterId, x.Code }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }

    public void Configure(EntityTypeBuilder<ProjectItemResource> builder)
    {
        builder.ToTable("project_item_resources");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.ProjectItemId).HasColumnName("project_item_id").IsRequired();
        builder.Property(x => x.SourceCatalogResourceId).HasColumnName("source_catalog_resource_id");
        builder.Property(x => x.ResourceCode).HasColumnName("resource_code").HasMaxLength(24).IsRequired();
        builder.Property(x => x.ResourceType).HasColumnName("resource_type").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ResourceName).HasColumnName("resource_name").HasMaxLength(250).IsRequired();
        builder.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        builder.Property(x => x.UnitPrice).HasColumnName("unit_price").IsRequired();
        builder.Property(x => x.Yield).HasColumnName("yield").HasRatePrecision().IsRequired();
        builder.Property(x => x.WastePercentage).HasColumnName("waste_percentage").IsRequired();
        builder.Property(x => x.EffectiveQuantity).HasColumnName("effective_quantity").HasRatePrecision().IsRequired();
        builder.Property(x => x.LineDirectCost).HasColumnName("line_direct_cost").IsRequired();

        builder.HasIndex(x => new { x.ProjectItemId, x.ResourceCode }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

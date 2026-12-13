using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class CatalogChapterConfiguration : IEntityTypeConfiguration<CatalogChapter>
{
    public void Configure(EntityTypeBuilder<CatalogChapter> builder)
    {
        builder.ToTable("catalog_chapters");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.TemplateId).HasColumnName("template_id").IsRequired();
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(16).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(1000);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").IsRequired();

        builder.HasMany(x => x.SubChapters)
            .WithOne(x => x.Chapter)
            .HasForeignKey(x => x.ChapterId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TemplateId, x.Code }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

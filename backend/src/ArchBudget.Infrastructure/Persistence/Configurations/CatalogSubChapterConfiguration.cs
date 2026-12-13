using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class CatalogSubChapterConfiguration : IEntityTypeConfiguration<CatalogSubChapter>
{
    public void Configure(EntityTypeBuilder<CatalogSubChapter> builder)
    {
        builder.ToTable("catalog_subchapters");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id");
        builder.Property(x => x.ChapterId).HasColumnName("chapter_id").IsRequired();
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(20).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(1000);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").IsRequired();

        builder.HasMany(x => x.Items)
            .WithOne(x => x.SubChapter)
            .HasForeignKey(x => x.SubChapterId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ChapterId, x.Code }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

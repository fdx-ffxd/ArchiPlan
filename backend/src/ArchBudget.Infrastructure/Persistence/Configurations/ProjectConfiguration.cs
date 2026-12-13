using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("projects");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(24).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(250).IsRequired();
        builder.Property(x => x.Location).HasColumnName("location").HasMaxLength(300).IsRequired();
        builder.Property(x => x.CoveredAreaM2).HasColumnName("covered_area_m2").IsRequired();
        builder.Property(x => x.SemiCoveredAreaM2).HasColumnName("semi_covered_area_m2").IsRequired();
        builder.Property(x => x.ClientName).HasColumnName("client_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ClientTaxId).HasColumnName("client_tax_id").HasMaxLength(64);
        builder.Property(x => x.ClientAddress).HasColumnName("client_address").HasMaxLength(300);
        builder.Property(x => x.ClientContact).HasColumnName("client_contact").HasMaxLength(200);
        builder.Property(x => x.ExecutionTermDays).HasColumnName("execution_term_days").IsRequired();
        builder.Property(x => x.OfferValidityDays).HasColumnName("offer_validity_days").IsRequired();
        builder.Property(x => x.PaymentTerms).HasColumnName("payment_terms").HasMaxLength(1500).IsRequired();
        builder.Property(x => x.Exclusions).HasColumnName("exclusions").HasMaxLength(2000).IsRequired();
        builder.Property(x => x.TechnicalNotes).HasColumnName("technical_notes").HasMaxLength(2000).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasMany(x => x.Versions)
            .WithOne(x => x.Project)
            .HasForeignKey(x => x.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
    }
}

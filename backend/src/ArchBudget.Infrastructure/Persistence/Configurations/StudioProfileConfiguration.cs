using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class StudioProfileConfiguration : IEntityTypeConfiguration<StudioProfile>
{
    public void Configure(EntityTypeBuilder<StudioProfile> builder)
    {
        builder.ToTable("studio_profiles");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.StudioName).HasColumnName("studio_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ProfessionalLicense).HasColumnName("professional_license").HasMaxLength(120);
        builder.Property(x => x.Address).HasColumnName("address").HasMaxLength(300);
        builder.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(80);
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(256);
        builder.Property(x => x.LogoFileName).HasColumnName("logo_file_name").HasMaxLength(260);
        builder.Property(x => x.LogoContentType).HasColumnName("logo_content_type").HasMaxLength(64);
        builder.Property(x => x.LogoStoragePath).HasColumnName("logo_storage_path").HasMaxLength(500);
        builder.Property(x => x.DefaultPaymentTerms).HasColumnName("default_payment_terms").HasMaxLength(1000);
        builder.Property(x => x.DefaultExclusions).HasColumnName("default_exclusions").HasMaxLength(2000);
        builder.Property(x => x.DefaultFooterText).HasColumnName("default_footer_text").HasMaxLength(1000);
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

        builder.HasIndex(x => x.TenantId).IsUnique();
    }
}

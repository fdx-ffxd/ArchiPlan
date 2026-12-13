using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class StudioProfile : ITenantScopedEntity
{
    public const long MaxLogoSizeBytes = 2 * 1024 * 1024;

    private static readonly HashSet<string> AllowedLogoContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png",
        "image/jpeg",
        "image/svg+xml"
    };

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public string StudioName { get; private set; } = string.Empty;
    public string? ProfessionalLicense { get; private set; }
    public string? Address { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? LogoFileName { get; private set; }
    public string? LogoContentType { get; private set; }
    public string? LogoStoragePath { get; private set; }
    public string? DefaultPaymentTerms { get; private set; }
    public string? DefaultExclusions { get; private set; }
    public string? DefaultFooterText { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private StudioProfile()
    {
    }

    public static StudioProfile Create(
        Guid tenantId,
        string studioName,
        string? professionalLicense,
        string? address,
        string? phone,
        string? email,
        string? defaultPaymentTerms,
        string? defaultExclusions,
        string? defaultFooterText,
        DateTimeOffset updatedAtUtc)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (string.IsNullOrWhiteSpace(studioName))
        {
            throw new ArgumentException("El nombre del estudio es obligatorio.", nameof(studioName));
        }

        return new StudioProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StudioName = studioName.Trim(),
            ProfessionalLicense = NormalizeOptional(professionalLicense, 120),
            Address = NormalizeOptional(address, 300),
            Phone = NormalizeOptional(phone, 80),
            Email = NormalizeOptional(email, 256),
            DefaultPaymentTerms = NormalizeOptional(defaultPaymentTerms, 1000),
            DefaultExclusions = NormalizeOptional(defaultExclusions, 2000),
            DefaultFooterText = NormalizeOptional(defaultFooterText, 1000),
            UpdatedAtUtc = updatedAtUtc
        };
    }

    public void Update(
        string studioName,
        string? professionalLicense,
        string? address,
        string? phone,
        string? email,
        string? defaultPaymentTerms,
        string? defaultExclusions,
        string? defaultFooterText,
        DateTimeOffset updatedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(studioName))
        {
            throw new ArgumentException("El nombre del estudio es obligatorio.", nameof(studioName));
        }

        StudioName = studioName.Trim();
        ProfessionalLicense = NormalizeOptional(professionalLicense, 120);
        Address = NormalizeOptional(address, 300);
        Phone = NormalizeOptional(phone, 80);
        Email = NormalizeOptional(email, 256);
        DefaultPaymentTerms = NormalizeOptional(defaultPaymentTerms, 1000);
        DefaultExclusions = NormalizeOptional(defaultExclusions, 2000);
        DefaultFooterText = NormalizeOptional(defaultFooterText, 1000);
        UpdatedAtUtc = updatedAtUtc;
    }

    public static void ValidateLogo(string contentType, long byteLength)
    {
        if (string.IsNullOrWhiteSpace(contentType) || !AllowedLogoContentTypes.Contains(contentType.Trim()))
        {
            throw new ArgumentException(
                "Formato de logotipo no permitido. Solo se admiten archivos PNG, JPG o SVG.",
                nameof(contentType));
        }

        if (byteLength <= 0 || byteLength > MaxLogoSizeBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(byteLength),
                byteLength,
                "El logotipo debe pesar entre 1 byte y 2 MB.");
        }
    }

    public void SetLogo(string fileName, string contentType, string storagePath, DateTimeOffset updatedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(storagePath))
        {
            throw new ArgumentException("Los metadatos del logotipo son obligatorios.");
        }

        LogoFileName = fileName.Trim();
        LogoContentType = contentType.Trim().ToLowerInvariant();
        LogoStoragePath = storagePath.Trim();
        UpdatedAtUtc = updatedAtUtc;
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }
}

using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class CatalogTemplate : IGlobalOrTenantEntity
{
    private readonly List<CatalogChapter> _chapters = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public PresetTypology Typology { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public bool IsSystemPreset { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public IReadOnlyCollection<CatalogChapter> Chapters => _chapters;

    private CatalogTemplate()
    {
    }

    public static CatalogTemplate Create(
        Guid? tenantId,
        PresetTypology typology,
        string code,
        string name,
        string description,
        bool isSystemPreset,
        DateTimeOffset createdAtUtc)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("El código de tipología es obligatorio.", nameof(code));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre de la plantilla es obligatorio.", nameof(name));
        }

        return new CatalogTemplate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Typology = typology,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
            IsSystemPreset = isSystemPreset,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void Update(string name, string description, DateTimeOffset updatedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre de la plantilla es obligatorio.", nameof(name));
        }

        Name = name.Trim();
        Description = description?.Trim() ?? string.Empty;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void Touch(DateTimeOffset updatedAtUtc)
    {
        UpdatedAtUtc = updatedAtUtc;
    }
}

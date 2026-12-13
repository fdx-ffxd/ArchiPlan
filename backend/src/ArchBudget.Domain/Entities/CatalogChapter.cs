using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public sealed class CatalogChapter : IGlobalOrTenantEntity
{
    private readonly List<CatalogSubChapter> _subChapters = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid TemplateId { get; private set; }
    public CatalogTemplate? Template { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public IReadOnlyCollection<CatalogSubChapter> SubChapters => _subChapters;

    private CatalogChapter()
    {
    }

    public static CatalogChapter Create(
        Guid? tenantId,
        Guid templateId,
        string code,
        string name,
        string? description,
        int sortOrder)
    {
        if (templateId == Guid.Empty)
        {
            throw new ArgumentException("La plantilla asociada es obligatoria.", nameof(templateId));
        }

        var validCode = AlphanumericCode.Create(code, AlphanumericCodeLevel.Category).Value;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del rubro es obligatorio.", nameof(name));
        }

        return new CatalogChapter
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TemplateId = templateId,
            Code = validCode,
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            SortOrder = sortOrder
        };
    }

    public void Update(string name, string? description, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del rubro es obligatorio.", nameof(name));
        }

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SortOrder = sortOrder;
    }
}

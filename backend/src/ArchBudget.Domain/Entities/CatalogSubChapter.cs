using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class CatalogSubChapter : IGlobalOrTenantEntity
{
    private readonly List<CatalogItem> _items = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid ChapterId { get; private set; }
    public CatalogChapter? Chapter { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public IReadOnlyCollection<CatalogItem> Items => _items;

    private CatalogSubChapter()
    {
    }

    public static CatalogSubChapter Create(
        Guid? tenantId,
        Guid chapterId,
        string parentChapterCode,
        string code,
        string name,
        string? description,
        int sortOrder)
    {
        if (chapterId == Guid.Empty)
        {
            throw new ArgumentException("El rubro padre es obligatorio.", nameof(chapterId));
        }

        var validCode = AlphanumericCodeGenerator.ValidateSubChapterCode(code, parentChapterCode);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del subrubro es obligatorio.", nameof(name));
        }

        return new CatalogSubChapter
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ChapterId = chapterId,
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
            throw new ArgumentException("El nombre del subrubro es obligatorio.", nameof(name));
        }

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SortOrder = sortOrder;
    }
}

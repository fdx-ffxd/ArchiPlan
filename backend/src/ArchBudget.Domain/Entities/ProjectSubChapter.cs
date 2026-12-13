using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class ProjectSubChapter : ITenantScopedEntity
{
    private readonly List<ProjectItem> _items = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid ProjectChapterId { get; private set; }
    public ProjectChapter? ProjectChapter { get; private set; }
    public Guid? SourceCatalogSubChapterId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public decimal DirectTotal { get; private set; }
    public IReadOnlyCollection<ProjectItem> Items => _items;

    private ProjectSubChapter()
    {
    }

    public static ProjectSubChapter Create(
        Guid tenantId,
        Guid projectChapterId,
        Guid? sourceCatalogSubChapterId,
        string parentChapterCode,
        string code,
        string name,
        string? description,
        int sortOrder)
    {
        var validCode = AlphanumericCodeGenerator.ValidateSubChapterCode(code, parentChapterCode);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del subrubro es obligatorio.", nameof(name));
        }

        return new ProjectSubChapter
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectChapterId = projectChapterId,
            SourceCatalogSubChapterId = sourceCatalogSubChapterId,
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

    public void ApplyCalculatedTotal(decimal directTotal)
    {
        DirectTotal = MoneyRounding.RoundCurrency(directTotal);
    }
}

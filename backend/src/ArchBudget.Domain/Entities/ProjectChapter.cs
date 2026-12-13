using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public sealed class ProjectChapter : ITenantScopedEntity
{
    private readonly List<ProjectSubChapter> _subChapters = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid BudgetVersionId { get; private set; }
    public BudgetVersion? BudgetVersion { get; private set; }
    public Guid? SourceCatalogChapterId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public decimal DirectTotal { get; private set; }
    public IReadOnlyCollection<ProjectSubChapter> SubChapters => _subChapters;

    private ProjectChapter()
    {
    }

    public static ProjectChapter Create(
        Guid tenantId,
        Guid budgetVersionId,
        Guid? sourceCatalogChapterId,
        string code,
        string name,
        string? description,
        int sortOrder)
    {
        var validCode = AlphanumericCode.Create(code, AlphanumericCodeLevel.Category).Value;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del rubro es obligatorio.", nameof(name));
        }

        return new ProjectChapter
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BudgetVersionId = budgetVersionId,
            SourceCatalogChapterId = sourceCatalogChapterId,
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

    public void ApplyCalculatedTotal(decimal directTotal)
    {
        DirectTotal = MoneyRounding.RoundCurrency(directTotal);
    }
}

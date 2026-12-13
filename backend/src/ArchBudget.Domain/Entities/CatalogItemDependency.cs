using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class CatalogItemDependency : IGlobalOrTenantEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid TemplateId { get; private set; }
    public CatalogTemplate? Template { get; private set; }
    public string ItemCode { get; private set; } = string.Empty;
    public string PredecessorItemCode { get; private set; } = string.Empty;
    public ScheduleDependencyType DependencyType { get; private set; } = ScheduleDependencyType.FS;
    public int LagDays { get; private set; }

    private CatalogItemDependency()
    {
    }

    public static CatalogItemDependency Create(
        Guid? tenantId,
        Guid templateId,
        string itemCode,
        string predecessorItemCode,
        ScheduleDependencyType dependencyType,
        int lagDays)
    {
        if (templateId == Guid.Empty)
        {
            throw new ArgumentException("La plantilla de catálogo es obligatoria.", nameof(templateId));
        }

        if (string.IsNullOrWhiteSpace(itemCode))
        {
            throw new ArgumentException("El código del ítem es obligatorio.", nameof(itemCode));
        }

        if (string.IsNullOrWhiteSpace(predecessorItemCode))
        {
            throw new ArgumentException("El código del ítem predecesor es obligatorio.", nameof(predecessorItemCode));
        }

        var normalizedItem = itemCode.Trim().ToUpperInvariant();
        var normalizedPredecessor = predecessorItemCode.Trim().ToUpperInvariant();

        if (normalizedItem.Length > 24 || normalizedPredecessor.Length > 24)
        {
            throw new ArgumentException("El código de ítem no puede superar los 24 caracteres.");
        }

        if (string.Equals(normalizedItem, normalizedPredecessor, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"El ítem '{normalizedItem}' no puede depender de sí mismo.",
                nameof(predecessorItemCode));
        }

        return new CatalogItemDependency
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TemplateId = templateId,
            ItemCode = normalizedItem,
            PredecessorItemCode = normalizedPredecessor,
            DependencyType = dependencyType,
            LagDays = lagDays
        };
    }

    public void Update(ScheduleDependencyType dependencyType, int lagDays)
    {
        DependencyType = dependencyType;
        LagDays = lagDays;
    }
}

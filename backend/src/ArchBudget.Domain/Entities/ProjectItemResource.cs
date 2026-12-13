using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public sealed class ProjectItemResource : ITenantScopedEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid ProjectItemId { get; private set; }
    public ProjectItem? ProjectItem { get; private set; }
    public Guid? SourceCatalogResourceId { get; private set; }
    public string ResourceCode { get; private set; } = string.Empty;
    public ResourceType ResourceType { get; private set; }
    public string ResourceName { get; private set; } = string.Empty;
    public string Unit { get; private set; } = string.Empty;
    public string CurrencyCode { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public decimal Yield { get; private set; }
    public decimal WastePercentage { get; private set; }
    public decimal EffectiveQuantity { get; private set; }
    public decimal LineDirectCost { get; private set; }

    private ProjectItemResource()
    {
    }

    public static ProjectItemResource Create(
        Guid tenantId,
        Guid projectItemId,
        Guid? sourceCatalogResourceId,
        string resourceCode,
        ResourceType resourceType,
        string resourceName,
        string unit,
        string currencyCode,
        decimal unitPrice,
        decimal yield,
        decimal wastePercentage)
    {
        var validCode = AlphanumericCodeGenerator.ValidateResourceCode(resourceCode, resourceType);
        if (string.IsNullOrWhiteSpace(resourceName))
        {
            throw new ArgumentException("El nombre del insumo es obligatorio.", nameof(resourceName));
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new ArgumentException("La unidad del insumo es obligatoria.", nameof(unit));
        }

        if (unitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), unitPrice, "El precio unitario no puede ser negativo.");
        }

        if (yield <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(yield), yield, "El consumo / rendimiento debe ser mayor a cero.");
        }

        if (wastePercentage < 0m || wastePercentage > 100m)
        {
            throw new ArgumentOutOfRangeException(nameof(wastePercentage), wastePercentage, "El desperdicio debe estar entre 0 y 100.");
        }

        var money = Money.Create(unitPrice, currencyCode);

        return new ProjectItemResource
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectItemId = projectItemId,
            SourceCatalogResourceId = sourceCatalogResourceId,
            ResourceCode = validCode,
            ResourceType = resourceType,
            ResourceName = resourceName.Trim(),
            Unit = unit.Trim(),
            CurrencyCode = money.CurrencyCode,
            UnitPrice = money.Amount,
            Yield = MoneyRounding.RoundRate(yield),
            WastePercentage = MoneyRounding.RoundAmount(wastePercentage)
        };
    }

    public void Update(
        string resourceName,
        string unit,
        string currencyCode,
        decimal unitPrice,
        decimal yield,
        decimal wastePercentage)
    {
        if (string.IsNullOrWhiteSpace(resourceName))
        {
            throw new ArgumentException("El nombre del insumo es obligatorio.", nameof(resourceName));
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new ArgumentException("La unidad del insumo es obligatoria.", nameof(unit));
        }

        if (unitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), unitPrice, "El precio unitario no puede ser negativo.");
        }

        if (yield <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(yield), yield, "El consumo / rendimiento debe ser mayor a cero.");
        }

        if (wastePercentage < 0m || wastePercentage > 100m)
        {
            throw new ArgumentOutOfRangeException(nameof(wastePercentage), wastePercentage, "El desperdicio debe estar entre 0 y 100.");
        }

        var money = Money.Create(unitPrice, currencyCode);
        ResourceName = resourceName.Trim();
        Unit = unit.Trim();
        CurrencyCode = money.CurrencyCode;
        UnitPrice = money.Amount;
        Yield = MoneyRounding.RoundRate(yield);
        WastePercentage = MoneyRounding.RoundAmount(wastePercentage);
    }

    public void SyncPriceFromCatalog(decimal newUnitPrice, string newCurrencyCode)
    {
        if (newUnitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(newUnitPrice), newUnitPrice, "El precio unitario no puede ser negativo.");
        }

        var money = Money.Create(newUnitPrice, newCurrencyCode);
        UnitPrice = money.Amount;
        CurrencyCode = money.CurrencyCode;
    }

    public void UpdateUnitPrice(decimal newUnitPrice)
    {
        if (newUnitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(newUnitPrice), newUnitPrice, "El precio unitario no puede ser negativo.");
        }

        UnitPrice = MoneyRounding.RoundCurrency(newUnitPrice);
    }

    public void ApplyCalculatedValues(decimal effectiveQuantity, decimal lineDirectCost)
    {
        EffectiveQuantity = MoneyRounding.RoundRate(effectiveQuantity);
        LineDirectCost = MoneyRounding.RoundCurrency(lineDirectCost);
    }

    public decimal CalculateDirectCost() =>
        Calculators.BudgetCalculationEngine.CalculateApuLine(Yield, WastePercentage, UnitPrice).LineDirectCost;
}

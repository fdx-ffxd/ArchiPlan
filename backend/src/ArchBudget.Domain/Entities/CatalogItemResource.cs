using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class CatalogItemResource : IGlobalOrTenantEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid CatalogItemId { get; private set; }
    public CatalogItem? CatalogItem { get; private set; }
    public Guid CatalogResourceId { get; private set; }
    public CatalogResource? CatalogResource { get; private set; }
    public decimal Yield { get; private set; }
    public decimal WastePercentage { get; private set; }

    private CatalogItemResource()
    {
    }

    public static CatalogItemResource Create(
        Guid? tenantId,
        Guid catalogItemId,
        Guid catalogResourceId,
        decimal yield,
        decimal wastePercentage)
    {
        if (catalogItemId == Guid.Empty)
        {
            throw new ArgumentException("El ítem del catálogo es obligatorio.", nameof(catalogItemId));
        }

        if (catalogResourceId == Guid.Empty)
        {
            throw new ArgumentException("El insumo del catálogo es obligatorio.", nameof(catalogResourceId));
        }

        if (yield <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(yield),
                yield,
                "El rendimiento / consumo unitario debe ser mayor a cero.");
        }

        if (wastePercentage < 0m || wastePercentage > 100m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(wastePercentage),
                wastePercentage,
                "El porcentaje de desperdicio debe estar entre 0 y 100.");
        }

        return new CatalogItemResource
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CatalogItemId = catalogItemId,
            CatalogResourceId = catalogResourceId,
            Yield = MoneyRounding.RoundRate(yield),
            WastePercentage = MoneyRounding.RoundAmount(wastePercentage)
        };
    }

    public void Update(decimal yield, decimal wastePercentage)
    {
        if (yield <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(yield),
                yield,
                "El rendimiento / consumo unitario debe ser mayor a cero.");
        }

        if (wastePercentage < 0m || wastePercentage > 100m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(wastePercentage),
                wastePercentage,
                "El porcentaje de desperdicio debe estar entre 0 y 100.");
        }

        Yield = MoneyRounding.RoundRate(yield);
        WastePercentage = MoneyRounding.RoundAmount(wastePercentage);
    }

    public decimal CalculateDirectCost(decimal unitPrice)
    {
        var wasteFactor = 1m + MoneyRounding.Divide(WastePercentage, 100m, MoneyRounding.RateDecimals);
        return MoneyRounding.RoundAmount(Yield * wasteFactor * unitPrice);
    }
}

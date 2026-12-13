using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public sealed class CatalogResource : IGlobalOrTenantEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public ResourceType Type { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Unit { get; private set; } = string.Empty;
    public string CurrencyCode { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public DateOnly EffectiveDate { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private CatalogResource()
    {
    }

    public static CatalogResource Create(
        Guid? tenantId,
        string code,
        ResourceType type,
        string name,
        string unit,
        string currencyCode,
        decimal unitPrice,
        DateOnly effectiveDate,
        DateTimeOffset updatedAtUtc)
    {
        var validCode = AlphanumericCodeGenerator.ValidateResourceCode(code, type);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del insumo es obligatorio.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new ArgumentException("La unidad del insumo es obligatoria.", nameof(unit));
        }

        if (unitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(unitPrice),
                unitPrice,
                "El precio unitario no puede ser negativo.");
        }

        var validatedMoney = Money.Create(unitPrice, currencyCode);

        return new CatalogResource
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = validCode,
            Type = type,
            Name = name.Trim(),
            Unit = unit.Trim(),
            CurrencyCode = validatedMoney.CurrencyCode,
            UnitPrice = validatedMoney.Amount,
            EffectiveDate = effectiveDate,
            UpdatedAtUtc = updatedAtUtc
        };
    }

    public void Update(
        string name,
        string unit,
        string currencyCode,
        decimal unitPrice,
        DateOnly effectiveDate,
        DateTimeOffset updatedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del insumo es obligatorio.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new ArgumentException("La unidad del insumo es obligatoria.", nameof(unit));
        }

        if (unitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(unitPrice),
                unitPrice,
                "El precio unitario no puede ser negativo.");
        }

        var validatedMoney = Money.Create(unitPrice, currencyCode);

        Name = name.Trim();
        Unit = unit.Trim();
        CurrencyCode = validatedMoney.CurrencyCode;
        UnitPrice = validatedMoney.Amount;
        EffectiveDate = effectiveDate;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void UpdatePrice(decimal unitPrice, DateOnly effectiveDate, string? currencyCode, DateTimeOffset updatedAtUtc)
    {
        if (unitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(unitPrice),
                unitPrice,
                "El precio unitario no puede ser negativo.");
        }

        var resolvedCurrency = string.IsNullOrWhiteSpace(currencyCode) ? CurrencyCode : currencyCode;
        var validatedMoney = Money.Create(unitPrice, resolvedCurrency);

        CurrencyCode = validatedMoney.CurrencyCode;
        UnitPrice = validatedMoney.Amount;
        EffectiveDate = effectiveDate;
        UpdatedAtUtc = updatedAtUtc;
    }
}

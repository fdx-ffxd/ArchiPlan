using System.Text.RegularExpressions;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public sealed partial class SupplierQuote : ITenantScopedEntity
{
    [GeneratedRegex(@"^(MAT|MO|EQ|SC)-\d{4}$", RegexOptions.Compiled)]
    private static partial Regex ResourceCodeRegex();

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid SupplierId { get; private set; }
    public Supplier? Supplier { get; private set; }
    public string ResourceCode { get; private set; } = string.Empty;
    public string ResourceName { get; private set; } = string.Empty;
    public string Unit { get; private set; } = string.Empty;
    public string CurrencyCode { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public DateOnly QuoteDate { get; private set; }
    public DateOnly? ValidUntilDate { get; private set; }
    public string? PaymentTerms { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    private SupplierQuote()
    {
    }

    public static SupplierQuote Create(
        Guid tenantId,
        Guid supplierId,
        string resourceCode,
        string resourceName,
        string unit,
        string currencyCode,
        decimal unitPrice,
        DateOnly quoteDate,
        DateOnly? validUntilDate,
        string? paymentTerms,
        string? notes,
        DateTimeOffset createdAtUtc)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (supplierId == Guid.Empty)
        {
            throw new ArgumentException("El proveedor es obligatorio.", nameof(supplierId));
        }

        var normalizedCode = ValidateResourceCode(resourceCode);
        if (string.IsNullOrWhiteSpace(resourceName))
        {
            throw new ArgumentException("El nombre del insumo cotizado es obligatorio.", nameof(resourceName));
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new ArgumentException("La unidad del insumo cotizado es obligatoria.", nameof(unit));
        }

        if (unitPrice <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), unitPrice, "El precio cotizado debe ser mayor a cero.");
        }

        if (quoteDate == default)
        {
            throw new ArgumentException("La fecha de cotización es obligatoria.", nameof(quoteDate));
        }

        if (validUntilDate.HasValue && validUntilDate.Value < quoteDate)
        {
            throw new ArgumentException("La fecha de vigencia no puede ser anterior a la fecha de cotización.", nameof(validUntilDate));
        }

        var money = Money.Create(unitPrice, currencyCode);

        return new SupplierQuote
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SupplierId = supplierId,
            ResourceCode = normalizedCode,
            ResourceName = resourceName.Trim(),
            Unit = unit.Trim(),
            CurrencyCode = money.CurrencyCode,
            UnitPrice = money.Amount,
            QuoteDate = quoteDate,
            ValidUntilDate = validUntilDate,
            PaymentTerms = TrimOptional(paymentTerms, 200),
            Notes = TrimOptional(notes, 500),
            CreatedAtUtc = createdAtUtc
        };
    }

    public void Update(
        string resourceName,
        string unit,
        string currencyCode,
        decimal unitPrice,
        DateOnly quoteDate,
        DateOnly? validUntilDate,
        string? paymentTerms,
        string? notes,
        DateTimeOffset updatedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(resourceName))
        {
            throw new ArgumentException("El nombre del insumo cotizado es obligatorio.", nameof(resourceName));
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new ArgumentException("La unidad del insumo cotizado es obligatoria.", nameof(unit));
        }

        if (unitPrice <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), unitPrice, "El precio cotizado debe ser mayor a cero.");
        }

        if (quoteDate == default)
        {
            throw new ArgumentException("La fecha de cotización es obligatoria.", nameof(quoteDate));
        }

        if (validUntilDate.HasValue && validUntilDate.Value < quoteDate)
        {
            throw new ArgumentException("La fecha de vigencia no puede ser anterior a la fecha de cotización.", nameof(validUntilDate));
        }

        var money = Money.Create(unitPrice, currencyCode);
        ResourceName = resourceName.Trim();
        Unit = unit.Trim();
        CurrencyCode = money.CurrencyCode;
        UnitPrice = money.Amount;
        QuoteDate = quoteDate;
        ValidUntilDate = validUntilDate;
        PaymentTerms = TrimOptional(paymentTerms, 200);
        Notes = TrimOptional(notes, 500);
        UpdatedAtUtc = updatedAtUtc;
    }

    public static string ValidateResourceCode(string resourceCode)
    {
        if (string.IsNullOrWhiteSpace(resourceCode))
        {
            throw new ArgumentException("El código de insumo es obligatorio (ej. MAT-0001).", nameof(resourceCode));
        }

        var normalized = resourceCode.Trim().ToUpperInvariant();
        if (!ResourceCodeRegex().IsMatch(normalized))
        {
            throw new ArgumentException(
                $"El código de insumo '{resourceCode}' debe tener formato MAT-0001, MO-0001, EQ-0001 o SC-0001.",
                nameof(resourceCode));
        }

        return normalized;
    }

    private static string? TrimOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }
}

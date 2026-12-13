using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public sealed class ExchangeRate : IGlobalOrTenantEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public string BaseCurrency { get; private set; } = string.Empty;
    public string QuoteCurrency { get; private set; } = string.Empty;
    public DateOnly EffectiveDate { get; private set; }
    public decimal Rate { get; private set; }
    public string RateType { get; private set; } = string.Empty;
    public string? SourceNote { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    private ExchangeRate()
    {
    }

    public static ExchangeRate Create(
        Guid? tenantId,
        string baseCurrency,
        string quoteCurrency,
        DateOnly effectiveDate,
        decimal rate,
        string rateType,
        string? sourceNote,
        DateTimeOffset createdAtUtc)
    {
        var normalizedBase = Money.Zero(baseCurrency).CurrencyCode;
        var normalizedQuote = Money.Zero(quoteCurrency).CurrencyCode;

        if (string.Equals(normalizedBase, normalizedQuote, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "La moneda base y la moneda cotizada deben ser diferentes.",
                nameof(quoteCurrency));
        }

        if (effectiveDate == default)
        {
            throw new ArgumentException("La fecha de vigencia del tipo de cambio es obligatoria.", nameof(effectiveDate));
        }

        if (rate <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(rate), rate, "El tipo de cambio debe ser mayor a cero.");
        }

        var normalizedRateType = NormalizeRateType(rateType);

        return new ExchangeRate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BaseCurrency = normalizedBase,
            QuoteCurrency = normalizedQuote,
            EffectiveDate = effectiveDate,
            Rate = MoneyRounding.RoundRate(rate),
            RateType = normalizedRateType,
            SourceNote = NormalizeSourceNote(sourceNote),
            CreatedAtUtc = createdAtUtc
        };
    }

    public void Update(decimal rate, string? sourceNote, DateTimeOffset updatedAtUtc)
    {
        if (rate <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(rate), rate, "El tipo de cambio debe ser mayor a cero.");
        }

        Rate = MoneyRounding.RoundRate(rate);
        SourceNote = NormalizeSourceNote(sourceNote);
        UpdatedAtUtc = updatedAtUtc;
    }

    public static string NormalizeRateType(string rateType)
    {
        if (string.IsNullOrWhiteSpace(rateType))
        {
            throw new ArgumentException("El tipo de cotización es obligatorio (ej. OFICIAL, MEP, CONVENIO).", nameof(rateType));
        }

        var normalized = rateType.Trim().ToUpperInvariant();
        if (normalized.Length > 32)
        {
            throw new ArgumentException("El tipo de cotización no puede superar los 32 caracteres.", nameof(rateType));
        }

        return normalized;
    }

    private static string? NormalizeSourceNote(string? sourceNote)
    {
        if (string.IsNullOrWhiteSpace(sourceNote))
        {
            return null;
        }

        var trimmed = sourceNote.Trim();
        return trimmed.Length > 256 ? trimmed[..256] : trimmed;
    }
}

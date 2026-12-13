using System.Globalization;
using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public enum PriceIndexType
{
    IPC = 1,
    ICC = 2
}

public sealed class PriceIndexRecord : IGlobalOrTenantEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public PriceIndexType IndexType { get; private set; }
    public int PeriodYear { get; private set; }
    public int PeriodMonth { get; private set; }
    public decimal IndexValue { get; private set; }
    public decimal MonthlyVariationPercent { get; private set; }
    public string Source { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    public string PeriodCode => string.Create(CultureInfo.InvariantCulture, $"{PeriodYear:D4}-{PeriodMonth:D2}");

    private PriceIndexRecord()
    {
    }

    public static PriceIndexRecord Create(
        Guid? tenantId,
        PriceIndexType indexType,
        int periodYear,
        int periodMonth,
        decimal indexValue,
        decimal monthlyVariationPercent,
        string source,
        DateTimeOffset createdAtUtc)
    {
        if (!Enum.IsDefined(indexType))
        {
            throw new ArgumentOutOfRangeException(nameof(indexType), indexType, "El tipo de índice debe ser IPC o ICC.");
        }

        if (periodYear < 1990 || periodYear > 2100)
        {
            throw new ArgumentOutOfRangeException(nameof(periodYear), periodYear, "El año del período debe estar entre 1990 y 2100.");
        }

        if (periodMonth < 1 || periodMonth > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(periodMonth), periodMonth, "El mes del período debe estar entre 1 y 12.");
        }

        if (indexValue <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(indexValue), indexValue, "El valor del índice debe ser mayor a cero.");
        }

        if (string.IsNullOrWhiteSpace(source))
        {
            throw new ArgumentException("La fuente del índice es obligatoria (ej. INDEC, CAC).", nameof(source));
        }

        var trimmedSource = source.Trim();
        if (trimmedSource.Length > 128)
        {
            throw new ArgumentException("La fuente del índice no puede superar los 128 caracteres.", nameof(source));
        }

        return new PriceIndexRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            IndexType = indexType,
            PeriodYear = periodYear,
            PeriodMonth = periodMonth,
            IndexValue = MoneyRounding.RoundRate(indexValue),
            MonthlyVariationPercent = MoneyRounding.RoundPercentage(monthlyVariationPercent),
            Source = trimmedSource,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void Update(decimal indexValue, decimal monthlyVariationPercent, string source, DateTimeOffset updatedAtUtc)
    {
        if (indexValue <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(indexValue), indexValue, "El valor del índice debe ser mayor a cero.");
        }

        if (string.IsNullOrWhiteSpace(source))
        {
            throw new ArgumentException("La fuente del índice es obligatoria (ej. INDEC, CAC).", nameof(source));
        }

        var trimmedSource = source.Trim();
        if (trimmedSource.Length > 128)
        {
            throw new ArgumentException("La fuente del índice no puede superar los 128 caracteres.", nameof(source));
        }

        IndexValue = MoneyRounding.RoundRate(indexValue);
        MonthlyVariationPercent = MoneyRounding.RoundPercentage(monthlyVariationPercent);
        Source = trimmedSource;
        UpdatedAtUtc = updatedAtUtc;
    }

    public static PriceIndexType ParseIndexType(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new ArgumentException("El tipo de índice es obligatorio (IPC o ICC).", nameof(raw));
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "IPC" => PriceIndexType.IPC,
            "ICC" => PriceIndexType.ICC,
            _ => throw new ArgumentException($"Tipo de índice no soportado: '{raw}'. Use IPC o ICC.", nameof(raw))
        };
    }
}

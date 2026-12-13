using System.Globalization;
using System.Text.RegularExpressions;
using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public enum IndirectCostCategory
{
    GastosGenerales = 1,
    Beneficio = 2,
    Imprevistos = 3,
    Impuestos = 4,
    Financieros = 5,
    Otros = 6
}

public enum IndirectCostCalculationMode
{
    PercentageOfDirect = 1,
    PercentageOfSubtotal = 2,
    FixedAmount = 3
}

public sealed partial class IndirectCostItem : ITenantScopedEntity
{
    [GeneratedRegex(@"^IND-\d{2}$", RegexOptions.Compiled)]
    private static partial Regex CodeRegex();

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid BudgetVersionId { get; private set; }
    public BudgetVersion? BudgetVersion { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public IndirectCostCategory Category { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public IndirectCostCalculationMode CalculationMode { get; private set; }
    public decimal Value { get; private set; }
    public int ApplicationOrder { get; private set; }
    public decimal CalculatedAmountPrimary { get; private set; }
    public decimal CalculatedAmountSecondary { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    private IndirectCostItem()
    {
    }

    public static IndirectCostItem Create(
        Guid tenantId,
        Guid budgetVersionId,
        string code,
        IndirectCostCategory category,
        string description,
        IndirectCostCalculationMode calculationMode,
        decimal value,
        int applicationOrder,
        DateTimeOffset createdAtUtc)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (budgetVersionId == Guid.Empty)
        {
            throw new ArgumentException("La versión de presupuesto es obligatoria.", nameof(budgetVersionId));
        }

        var normalizedCode = ValidateCode(code);
        var normalizedDescription = ValidateDescription(description);
        ValidateModeAndValue(calculationMode, value);

        if (applicationOrder <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(applicationOrder),
                applicationOrder,
                "El orden de aplicación debe ser mayor a cero.");
        }

        return new IndirectCostItem
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BudgetVersionId = budgetVersionId,
            Code = normalizedCode,
            Category = category,
            Description = normalizedDescription,
            CalculationMode = calculationMode,
            Value = MoneyRounding.RoundCurrency(value),
            ApplicationOrder = applicationOrder,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void Update(
        IndirectCostCategory category,
        string description,
        IndirectCostCalculationMode calculationMode,
        decimal value,
        int applicationOrder,
        DateTimeOffset updatedAtUtc)
    {
        var normalizedDescription = ValidateDescription(description);
        ValidateModeAndValue(calculationMode, value);

        if (applicationOrder <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(applicationOrder),
                applicationOrder,
                "El orden de aplicación debe ser mayor a cero.");
        }

        Category = category;
        Description = normalizedDescription;
        CalculationMode = calculationMode;
        Value = MoneyRounding.RoundCurrency(value);
        ApplicationOrder = applicationOrder;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void ApplyCalculatedAmounts(decimal primaryAmount, decimal secondaryAmount)
    {
        CalculatedAmountPrimary = MoneyRounding.RoundCurrency(primaryAmount);
        CalculatedAmountSecondary = MoneyRounding.RoundCurrency(secondaryAmount);
    }

    public static string ValidateCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("El código de costo indirecto es obligatorio (ej. IND-01).", nameof(code));
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (!CodeRegex().IsMatch(normalized))
        {
            throw new ArgumentException(
                $"El código '{code}' no cumple el formato obligatorio IND-NN (ej. IND-01).",
                nameof(code));
        }

        return normalized;
    }

    public static string NextCode(IEnumerable<string> existingCodes)
    {
        ArgumentNullException.ThrowIfNull(existingCodes);

        var max = 0;
        foreach (var raw in existingCodes)
        {
            if (CodeRegex().IsMatch(raw)
                && int.TryParse(raw.AsSpan(4, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var num)
                && num > max)
            {
                max = num;
            }
        }

        if (max >= 99)
        {
            throw new InvalidOperationException("Se alcanzó el límite máximo de 99 líneas de costos indirectos (IND-99).");
        }

        return string.Create(CultureInfo.InvariantCulture, $"IND-{max + 1:D2}");
    }

    public static IndirectCostCategory ParseCategory(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new ArgumentException("La categoría del costo indirecto es obligatoria.", nameof(raw));
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "GASTOS_GENERALES" or "GASTOSGENERALES" => IndirectCostCategory.GastosGenerales,
            "BENEFICIO" => IndirectCostCategory.Beneficio,
            "IMPREVISTOS" => IndirectCostCategory.Imprevistos,
            "IMPUESTOS" => IndirectCostCategory.Impuestos,
            "FINANCIEROS" => IndirectCostCategory.Financieros,
            "OTROS" => IndirectCostCategory.Otros,
            _ => throw new ArgumentException($"Categoría de costo indirecto no válida: '{raw}'.", nameof(raw))
        };
    }

    public static string ToCategoryCode(IndirectCostCategory category) => category switch
    {
        IndirectCostCategory.GastosGenerales => "GASTOS_GENERALES",
        IndirectCostCategory.Beneficio => "BENEFICIO",
        IndirectCostCategory.Imprevistos => "IMPREVISTOS",
        IndirectCostCategory.Impuestos => "IMPUESTOS",
        IndirectCostCategory.Financieros => "FINANCIEROS",
        IndirectCostCategory.Otros => "OTROS",
        _ => "OTROS"
    };

    public static IndirectCostCalculationMode ParseCalculationMode(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new ArgumentException("El modo de cálculo del costo indirecto es obligatorio.", nameof(raw));
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "PERCENTAGE_OF_DIRECT" or "PERCENTAGEOFDIRECT" => IndirectCostCalculationMode.PercentageOfDirect,
            "PERCENTAGE_OF_SUBTOTAL" or "PERCENTAGEOFSUBTOTAL" => IndirectCostCalculationMode.PercentageOfSubtotal,
            "FIXED_AMOUNT" or "FIXEDAMOUNT" => IndirectCostCalculationMode.FixedAmount,
            _ => throw new ArgumentException($"Modo de cálculo de costo indirecto no válido: '{raw}'.", nameof(raw))
        };
    }

    public static string ToModeCode(IndirectCostCalculationMode mode) => mode switch
    {
        IndirectCostCalculationMode.PercentageOfDirect => "PERCENTAGE_OF_DIRECT",
        IndirectCostCalculationMode.PercentageOfSubtotal => "PERCENTAGE_OF_SUBTOTAL",
        IndirectCostCalculationMode.FixedAmount => "FIXED_AMOUNT",
        _ => "PERCENTAGE_OF_DIRECT"
    };

    private static string ValidateDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("La descripción del costo indirecto es obligatoria.", nameof(description));
        }

        var trimmed = description.Trim();
        if (trimmed.Length > 256)
        {
            throw new ArgumentException("La descripción no puede superar los 256 caracteres.", nameof(description));
        }

        return trimmed;
    }

    private static void ValidateModeAndValue(IndirectCostCalculationMode mode, decimal value)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Modo de cálculo no válido.");
        }

        if (value < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "El valor del costo indirecto no puede ser negativo.");
        }

        if (mode != IndirectCostCalculationMode.FixedAmount && value > 1000m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                "El porcentaje del costo indirecto debe estar entre 0 y 1000.");
        }
    }
}

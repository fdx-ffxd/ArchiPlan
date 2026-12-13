using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public enum FeeCalculationMode
{
    Percentage = 1,
    FixedGlobal = 2
}

public enum FeeCalculationBase
{
    DirectCost = 1,
    DirectPlusIndirect = 2
}

public enum ContributionCalculationMode
{
    PercentageOfFees = 1,
    PercentageOfWork = 2,
    FixedGlobal = 3
}

public sealed class ProfessionalFeeConfig : ITenantScopedEntity
{
    public const string DefaultClientIndirectLabel = "Costos Indirectos, Gastos Generales y Gestión de Obra";

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid BudgetVersionId { get; private set; }
    public BudgetVersion? BudgetVersion { get; private set; }

    public FeeCalculationMode FeeMode { get; private set; }
    public FeeCalculationBase FeeBase { get; private set; }
    public decimal FeeValue { get; private set; }

    public ContributionCalculationMode PensionContributionMode { get; private set; }
    public decimal PensionContributionValue { get; private set; }

    public ContributionCalculationMode CollegeContributionMode { get; private set; }
    public decimal CollegeContributionValue { get; private set; }

    public string ClientGlobalIndirectLabel { get; private set; } = DefaultClientIndirectLabel;
    public bool ShowFeesAndContributionsInClientView { get; private set; } = true;

    public decimal CalculatedFeesPrimary { get; private set; }
    public decimal CalculatedFeesSecondary { get; private set; }
    public decimal CalculatedPensionPrimary { get; private set; }
    public decimal CalculatedPensionSecondary { get; private set; }
    public decimal CalculatedCollegePrimary { get; private set; }
    public decimal CalculatedCollegeSecondary { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    private ProfessionalFeeConfig()
    {
    }

    public static ProfessionalFeeConfig CreateDefault(
        Guid tenantId,
        Guid budgetVersionId,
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

        return new ProfessionalFeeConfig
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BudgetVersionId = budgetVersionId,
            FeeMode = FeeCalculationMode.Percentage,
            FeeBase = FeeCalculationBase.DirectPlusIndirect,
            FeeValue = 0.0000m,
            PensionContributionMode = ContributionCalculationMode.PercentageOfFees,
            PensionContributionValue = 0.0000m,
            CollegeContributionMode = ContributionCalculationMode.PercentageOfFees,
            CollegeContributionValue = 0.0000m,
            ClientGlobalIndirectLabel = DefaultClientIndirectLabel,
            ShowFeesAndContributionsInClientView = true,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void Update(
        FeeCalculationMode feeMode,
        FeeCalculationBase feeBase,
        decimal feeValue,
        ContributionCalculationMode pensionMode,
        decimal pensionValue,
        ContributionCalculationMode collegeMode,
        decimal collegeValue,
        string? clientGlobalIndirectLabel,
        bool showFeesAndContributionsInClientView,
        DateTimeOffset updatedAtUtc)
    {
        if (!Enum.IsDefined(feeMode))
        {
            throw new ArgumentOutOfRangeException(nameof(feeMode), feeMode, "Modo de honorarios no válido.");
        }

        if (!Enum.IsDefined(feeBase))
        {
            throw new ArgumentOutOfRangeException(nameof(feeBase), feeBase, "Base de cálculo de honorarios no válida.");
        }

        if (feeValue < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(feeValue), feeValue, "El valor de honorarios no puede ser negativo.");
        }

        if (feeMode == FeeCalculationMode.Percentage && feeValue > 1000m)
        {
            throw new ArgumentOutOfRangeException(nameof(feeValue), feeValue, "El porcentaje de honorarios excede el rango permitido.");
        }

        ValidateContribution(pensionMode, pensionValue, "Aportes Previsionales");
        ValidateContribution(collegeMode, collegeValue, "Aportes Colegiales");

        var resolvedLabel = string.IsNullOrWhiteSpace(clientGlobalIndirectLabel)
            ? DefaultClientIndirectLabel
            : clientGlobalIndirectLabel.Trim();
        if (resolvedLabel.Length > 256)
        {
            throw new ArgumentException("La etiqueta cliente de costos indirectos no puede superar los 256 caracteres.", nameof(clientGlobalIndirectLabel));
        }

        FeeMode = feeMode;
        FeeBase = feeBase;
        FeeValue = MoneyRounding.RoundCurrency(feeValue);
        PensionContributionMode = pensionMode;
        PensionContributionValue = MoneyRounding.RoundCurrency(pensionValue);
        CollegeContributionMode = collegeMode;
        CollegeContributionValue = MoneyRounding.RoundCurrency(collegeValue);
        ClientGlobalIndirectLabel = resolvedLabel;
        ShowFeesAndContributionsInClientView = showFeesAndContributionsInClientView;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void ApplyCalculatedTotals(
        decimal feesPrimary,
        decimal feesSecondary,
        decimal pensionPrimary,
        decimal pensionSecondary,
        decimal collegePrimary,
        decimal collegeSecondary)
    {
        CalculatedFeesPrimary = MoneyRounding.RoundCurrency(feesPrimary);
        CalculatedFeesSecondary = MoneyRounding.RoundCurrency(feesSecondary);
        CalculatedPensionPrimary = MoneyRounding.RoundCurrency(pensionPrimary);
        CalculatedPensionSecondary = MoneyRounding.RoundCurrency(pensionSecondary);
        CalculatedCollegePrimary = MoneyRounding.RoundCurrency(collegePrimary);
        CalculatedCollegeSecondary = MoneyRounding.RoundCurrency(collegeSecondary);
    }

    public static FeeCalculationMode ParseFeeMode(string raw) =>
        raw?.Trim().ToUpperInvariant() switch
        {
            "PERCENTAGE" => FeeCalculationMode.Percentage,
            "FIXED_GLOBAL" or "FIXEDGLOBAL" => FeeCalculationMode.FixedGlobal,
            _ => throw new ArgumentException($"Modo de honorarios no válido: '{raw}'. Use PERCENTAGE o FIXED_GLOBAL.", nameof(raw))
        };

    public static string ToFeeModeCode(FeeCalculationMode mode) => mode switch
    {
        FeeCalculationMode.Percentage => "PERCENTAGE",
        FeeCalculationMode.FixedGlobal => "FIXED_GLOBAL",
        _ => "PERCENTAGE"
    };

    public static FeeCalculationBase ParseFeeBase(string raw) =>
        raw?.Trim().ToUpperInvariant() switch
        {
            "DIRECT_COST" or "DIRECTCOST" => FeeCalculationBase.DirectCost,
            "DIRECT_PLUS_INDIRECT" or "DIRECTPLUSINDIRECT" => FeeCalculationBase.DirectPlusIndirect,
            _ => throw new ArgumentException($"Base de honorarios no válida: '{raw}'. Use DIRECT_COST o DIRECT_PLUS_INDIRECT.", nameof(raw))
        };

    public static string ToFeeBaseCode(FeeCalculationBase feeBase) => feeBase switch
    {
        FeeCalculationBase.DirectCost => "DIRECT_COST",
        FeeCalculationBase.DirectPlusIndirect => "DIRECT_PLUS_INDIRECT",
        _ => "DIRECT_PLUS_INDIRECT"
    };

    public static ContributionCalculationMode ParseContributionMode(string raw) =>
        raw?.Trim().ToUpperInvariant() switch
        {
            "PERCENTAGE_OF_FEES" or "PERCENTAGEOFFEES" => ContributionCalculationMode.PercentageOfFees,
            "PERCENTAGE_OF_WORK" or "PERCENTAGEOFWORK" => ContributionCalculationMode.PercentageOfWork,
            "FIXED_GLOBAL" or "FIXEDGLOBAL" => ContributionCalculationMode.FixedGlobal,
            _ => throw new ArgumentException(
                $"Modo de aporte no válido: '{raw}'. Use PERCENTAGE_OF_FEES, PERCENTAGE_OF_WORK o FIXED_GLOBAL.",
                nameof(raw))
        };

    public static string ToContributionModeCode(ContributionCalculationMode mode) => mode switch
    {
        ContributionCalculationMode.PercentageOfFees => "PERCENTAGE_OF_FEES",
        ContributionCalculationMode.PercentageOfWork => "PERCENTAGE_OF_WORK",
        ContributionCalculationMode.FixedGlobal => "FIXED_GLOBAL",
        _ => "PERCENTAGE_OF_FEES"
    };

    private static void ValidateContribution(ContributionCalculationMode mode, decimal value, string label)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, $"Modo de cálculo no válido para {label}.");
        }

        if (value < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"El valor de {label} no puede ser negativo.");
        }

        if (mode != ContributionCalculationMode.FixedGlobal && value > 1000m)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"El porcentaje de {label} excede el rango permitido.");
        }
    }
}

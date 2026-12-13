using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Calculators;

public sealed record CalculatedIndirectCostLine(
    Guid Id,
    string Code,
    IndirectCostCategory Category,
    string Description,
    IndirectCostCalculationMode CalculationMode,
    decimal Value,
    int ApplicationOrder,
    decimal BaseAmountAppliedPrimary,
    decimal CalculatedAmountPrimary,
    decimal CalculatedAmountSecondary,
    decimal CumulativeSubtotalAfterPrimary);

public sealed record CalculatedFinancialSummary(
    CalculatedBudgetTree DirectBudget,
    IReadOnlyList<CalculatedIndirectCostLine> IndirectCostLines,
    string ClientGlobalIndirectLabel,
    bool ShowFeesAndContributionsInClientView,
    FeeCalculationMode FeeMode,
    FeeCalculationBase FeeBase,
    decimal FeeValue,
    ContributionCalculationMode PensionContributionMode,
    decimal PensionContributionValue,
    ContributionCalculationMode CollegeContributionMode,
    decimal CollegeContributionValue,
    decimal DirectTotalPrimary,
    decimal DirectTotalSecondary,
    decimal IndirectTotalPrimary,
    decimal IndirectTotalSecondary,
    decimal WorkSubtotalPrimary,
    decimal WorkSubtotalSecondary,
    decimal ProfessionalFeesPrimary,
    decimal ProfessionalFeesSecondary,
    decimal PensionContributionPrimary,
    decimal PensionContributionSecondary,
    decimal CollegeContributionPrimary,
    decimal CollegeContributionSecondary,
    decimal TotalFeesAndContributionsPrimary,
    decimal TotalFeesAndContributionsSecondary,
    decimal GrandTotalPrimary,
    decimal GrandTotalSecondary);

public static class IndirectAndFeeCalculationEngine
{
    public static CalculatedFinancialSummary Calculate(
        BudgetVersion version,
        string? displayCurrencyCode = null)
    {
        ArgumentNullException.ThrowIfNull(version);

        var directTree = BudgetCalculationEngine.Calculate(version, displayCurrencyCode);
        return CalculateFromDirectTree(directTree, version.IndirectCostItems, version.ProfessionalFeeConfig);
    }

    public static CalculatedFinancialSummary CalculateFromDirectTree(
        CalculatedBudgetTree directTree,
        IEnumerable<IndirectCostItem> indirectCostItems,
        ProfessionalFeeConfig? feeConfig)
    {
        ArgumentNullException.ThrowIfNull(directTree);
        ArgumentNullException.ThrowIfNull(indirectCostItems);

        var baseCur = directTree.BaseCurrencyCode;
        var secCur = directTree.SecondaryCurrencyCode;
        var rate = directTree.AppliedExchangeRateValue;

        var directPrimary = directTree.TotalPrimaryCurrency;
        var directSecondary = directTree.TotalSecondaryCurrency;

        var orderedItems = indirectCostItems
            .OrderBy(x => x.ApplicationOrder)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ToList();

        var calculatedLines = new List<CalculatedIndirectCostLine>(orderedItems.Count);
        var runningSubtotal = directPrimary;
        var totalIndirectPrimary = 0m;
        var totalIndirectSecondary = 0m;

        foreach (var item in orderedItems)
        {
            var (baseApplied, amountPrimary) = item.CalculationMode switch
            {
                IndirectCostCalculationMode.PercentageOfDirect => (
                    directPrimary,
                    MoneyRounding.RoundMoney(directPrimary * (item.Value / 100m))),
                IndirectCostCalculationMode.PercentageOfSubtotal => (
                    runningSubtotal,
                    MoneyRounding.RoundMoney(runningSubtotal * (item.Value / 100m))),
                IndirectCostCalculationMode.FixedAmount => (
                    0.0000m,
                    MoneyRounding.RoundMoney(item.Value)),
                _ => throw new InvalidOperationException($"Modo de cálculo no soportado: {item.CalculationMode}.")
            };

            runningSubtotal = MoneyRounding.RoundMoney(runningSubtotal + amountPrimary);
            totalIndirectPrimary = MoneyRounding.RoundMoney(totalIndirectPrimary + amountPrimary);

            var amountSecondary = ToSecondaryMoney(amountPrimary, baseCur, secCur, rate);
            totalIndirectSecondary = MoneyRounding.RoundMoney(totalIndirectSecondary + amountSecondary);

            calculatedLines.Add(new CalculatedIndirectCostLine(
                item.Id,
                item.Code,
                item.Category,
                item.Description,
                item.CalculationMode,
                item.Value,
                item.ApplicationOrder,
                baseApplied,
                amountPrimary,
                amountSecondary,
                runningSubtotal));
        }

        var workSubtotalPrimary = MoneyRounding.RoundMoney(directPrimary + totalIndirectPrimary);
        var workSubtotalSecondary = MoneyRounding.RoundMoney(directSecondary + totalIndirectSecondary);

        var feeMode = feeConfig?.FeeMode ?? FeeCalculationMode.Percentage;
        var feeBase = feeConfig?.FeeBase ?? FeeCalculationBase.DirectPlusIndirect;
        var feeValue = feeConfig?.FeeValue ?? 0.0000m;
        var pensionMode = feeConfig?.PensionContributionMode ?? ContributionCalculationMode.PercentageOfFees;
        var pensionValue = feeConfig?.PensionContributionValue ?? 0.0000m;
        var collegeMode = feeConfig?.CollegeContributionMode ?? ContributionCalculationMode.PercentageOfFees;
        var collegeValue = feeConfig?.CollegeContributionValue ?? 0.0000m;
        var clientIndirectLabel = feeConfig?.ClientGlobalIndirectLabel ?? ProfessionalFeeConfig.DefaultClientIndirectLabel;
        var showFeesInClient = feeConfig?.ShowFeesAndContributionsInClientView ?? true;

        var feeBaseAmountPrimary = feeBase == FeeCalculationBase.DirectCost
            ? directPrimary
            : workSubtotalPrimary;

        var feesPrimary = feeMode == FeeCalculationMode.Percentage
            ? MoneyRounding.RoundMoney(feeBaseAmountPrimary * (feeValue / 100m))
            : MoneyRounding.RoundMoney(feeValue);

        var feesSecondary = ToSecondaryMoney(feesPrimary, baseCur, secCur, rate);

        var pensionPrimary = ComputeContribution(pensionMode, pensionValue, feesPrimary, workSubtotalPrimary);
        var pensionSecondary = ToSecondaryMoney(pensionPrimary, baseCur, secCur, rate);

        var collegePrimary = ComputeContribution(collegeMode, collegeValue, feesPrimary, workSubtotalPrimary);
        var collegeSecondary = ToSecondaryMoney(collegePrimary, baseCur, secCur, rate);

        var totalFeesAndContribPrimary = MoneyRounding.RoundMoney(feesPrimary + pensionPrimary + collegePrimary);
        var totalFeesAndContribSecondary = MoneyRounding.RoundMoney(feesSecondary + pensionSecondary + collegeSecondary);

        var grandTotalPrimary = MoneyRounding.RoundMoney(workSubtotalPrimary + totalFeesAndContribPrimary);
        var grandTotalSecondary = MoneyRounding.RoundMoney(workSubtotalSecondary + totalFeesAndContribSecondary);

        return new CalculatedFinancialSummary(
            directTree,
            calculatedLines,
            clientIndirectLabel,
            showFeesInClient,
            feeMode,
            feeBase,
            feeValue,
            pensionMode,
            pensionValue,
            collegeMode,
            collegeValue,
            directPrimary,
            directSecondary,
            totalIndirectPrimary,
            totalIndirectSecondary,
            workSubtotalPrimary,
            workSubtotalSecondary,
            feesPrimary,
            feesSecondary,
            pensionPrimary,
            pensionSecondary,
            collegePrimary,
            collegeSecondary,
            totalFeesAndContribPrimary,
            totalFeesAndContribSecondary,
            grandTotalPrimary,
            grandTotalSecondary);
    }

    public static CalculatedFinancialSummary RecalculateAndApply(BudgetVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);

        BudgetCalculationEngine.RecalculateAndApply(version);
        var summary = Calculate(version);

        var itemsById = version.IndirectCostItems.ToDictionary(x => x.Id);
        foreach (var line in summary.IndirectCostLines)
        {
            if (itemsById.TryGetValue(line.Id, out var entity))
            {
                entity.ApplyCalculatedAmounts(line.CalculatedAmountPrimary, line.CalculatedAmountSecondary);
            }
        }

        version.ProfessionalFeeConfig?.ApplyCalculatedTotals(
            summary.ProfessionalFeesPrimary,
            summary.ProfessionalFeesSecondary,
            summary.PensionContributionPrimary,
            summary.PensionContributionSecondary,
            summary.CollegeContributionPrimary,
            summary.CollegeContributionSecondary);

        version.ApplyFinancialTotals(
            summary.IndirectTotalPrimary,
            summary.IndirectTotalSecondary,
            summary.GrandTotalPrimary,
            summary.GrandTotalSecondary);

        return summary;
    }

    private static decimal ToSecondaryMoney(
        decimal primaryAmount,
        string baseCur,
        string secCur,
        decimal rate) =>
        MoneyRounding.RoundMoney(
            BudgetCalculationEngine.ConvertCurrency(primaryAmount, baseCur, secCur, baseCur, secCur, rate));

    private static decimal ComputeContribution(
        ContributionCalculationMode mode,
        decimal value,
        decimal feesPrimary,
        decimal workSubtotalPrimary) =>
        mode switch
        {
            ContributionCalculationMode.PercentageOfFees => MoneyRounding.RoundMoney(feesPrimary * (value / 100m)),
            ContributionCalculationMode.PercentageOfWork => MoneyRounding.RoundMoney(workSubtotalPrimary * (value / 100m)),
            ContributionCalculationMode.FixedGlobal => MoneyRounding.RoundMoney(value),
            _ => throw new InvalidOperationException($"Modo de aporte no soportado: {mode}.")
        };
}

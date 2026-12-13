using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Calculators;

public sealed record ResourceWasteVariance(
    Guid ItemId,
    string ItemCode,
    Guid ResourceId,
    string ResourceCode,
    ResourceType ResourceType,
    string ResourceName,
    string Unit,
    decimal TheoreticalNetQuantity,
    decimal TheoreticalWasteQuantity,
    decimal TheoreticalGrossQuantity,
    decimal TheoreticalWastePercent,
    decimal ActualConsumedQuantity,
    decimal ActualWasteQuantity,
    decimal ActualWastePercent,
    decimal ExcessWasteDeviation,
    decimal BudgetedUnitPriceBase,
    decimal ActualUnitPriceBase,
    decimal BudgetedResourceCostPrimary,
    decimal ActualPaidResourcePrimary,
    decimal ExcessWasteEconomicImpactPrimary,
    decimal ExcessWasteEconomicImpactSecondary);

public sealed record ItemVarianceEntry(
    Guid ItemId,
    string Code,
    string Name,
    string Unit,
    decimal TakeoffQuantity,
    decimal BudgetedAmountPrimary,
    decimal BudgetedAmountSecondary,
    decimal ActualPaidAmountPrimary,
    decimal ActualPaidAmountSecondary,
    decimal EconomicVariancePrimary,
    decimal EconomicVarianceSecondary,
    decimal EconomicVariancePercent,
    string VarianceStatus,
    int ExpenseCount,
    IReadOnlyList<ResourceWasteVariance> ResourceWasteVariances);

public sealed record SubChapterVarianceEntry(
    Guid SubChapterId,
    string Code,
    string Name,
    decimal BudgetedAmountPrimary,
    decimal BudgetedAmountSecondary,
    decimal ActualPaidAmountPrimary,
    decimal ActualPaidAmountSecondary,
    decimal EconomicVariancePrimary,
    decimal EconomicVarianceSecondary,
    decimal EconomicVariancePercent,
    string VarianceStatus,
    IReadOnlyList<ItemVarianceEntry> Items);

public sealed record ChapterVarianceEntry(
    Guid ChapterId,
    string Code,
    string Name,
    decimal BudgetedAmountPrimary,
    decimal BudgetedAmountSecondary,
    decimal ActualPaidAmountPrimary,
    decimal ActualPaidAmountSecondary,
    decimal EconomicVariancePrimary,
    decimal EconomicVarianceSecondary,
    decimal EconomicVariancePercent,
    string VarianceStatus,
    IReadOnlyList<SubChapterVarianceEntry> SubChapters);

public sealed record ProjectVarianceReport(
    Guid ProjectId,
    Guid BudgetVersionId,
    string VersionCode,
    BudgetVersionStatus Status,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    decimal AppliedExchangeRateValue,
    DateOnly AppliedExchangeRateDate,
    decimal BudgetedTotalPrimary,
    decimal BudgetedTotalSecondary,
    decimal ActualPaidTotalPrimary,
    decimal ActualPaidTotalSecondary,
    decimal EconomicVariancePrimary,
    decimal EconomicVarianceSecondary,
    decimal EconomicVariancePercent,
    string VarianceStatus,
    decimal TotalExcessWasteImpactPrimary,
    decimal TotalExcessWasteImpactSecondary,
    int TotalExpensesCount,
    IReadOnlyList<ChapterVarianceEntry> Chapters,
    IReadOnlyList<ResourceWasteVariance> AllResourceWasteVariances);

public static class VarianceAndWasteCalculator
{
    public static ProjectVarianceReport Calculate(
        BudgetVersion version,
        IReadOnlyList<ActualExecutionExpense> expenses)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(expenses);

        var tree = BudgetCalculationEngine.Calculate(version);
        var baseCur = tree.BaseCurrencyCode;
        var secCur = tree.SecondaryCurrencyCode;
        var versionRate = tree.AppliedExchangeRateValue;

        var homogenizedByItem = expenses
            .GroupBy(e => e.ProjectItemId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e =>
                {
                    var paidPrimary = BudgetCalculationEngine.ConvertCurrency(
                        e.PaidAmount,
                        e.CurrencyCode,
                        baseCur,
                        baseCur,
                        secCur,
                        e.AppliedExchangeRate);

                    var paidSecondary = BudgetCalculationEngine.ConvertCurrency(
                        e.PaidAmount,
                        e.CurrencyCode,
                        secCur,
                        baseCur,
                        secCur,
                        e.AppliedExchangeRate);

                    return (Expense: e, PaidPrimary: paidPrimary, PaidSecondary: paidSecondary);
                }).ToList());

        var chapters = new List<ChapterVarianceEntry>(tree.Chapters.Count);
        var allWasteVariances = new List<ResourceWasteVariance>();

        var projectBudgetPrimary = 0m;
        var projectBudgetSecondary = 0m;
        var projectActualPrimary = 0m;
        var projectActualSecondary = 0m;
        var projectExpenseCount = 0;

        foreach (var chapter in tree.Chapters)
        {
            var subEntries = new List<SubChapterVarianceEntry>(chapter.SubChapters.Count);
            var chBudgetPrimary = 0m;
            var chBudgetSecondary = 0m;
            var chActualPrimary = 0m;
            var chActualSecondary = 0m;
            var chExpenses = 0;

            foreach (var sub in chapter.SubChapters)
            {
                var itemEntries = new List<ItemVarianceEntry>(sub.Items.Count);
                var subBudgetPrimary = 0m;
                var subBudgetSecondary = 0m;
                var subActualPrimary = 0m;
                var subActualSecondary = 0m;
                var subExpenses = 0;

                foreach (var item in sub.Items)
                {
                    homogenizedByItem.TryGetValue(item.ItemId, out var itemExpenses);
                    itemExpenses ??= [];

                    var actualPrimary = MoneyRounding.RoundMoney(itemExpenses.Sum(x => x.PaidPrimary));
                    var actualSecondary = MoneyRounding.RoundMoney(itemExpenses.Sum(x => x.PaidSecondary));

                    var variancePrimary = MoneyRounding.RoundMoney(actualPrimary - item.ItemDirectTotal);
                    var varianceSecondary = MoneyRounding.RoundMoney(actualSecondary - item.ItemDirectTotalSecondary);
                    var variancePercent = ComputeVariancePercent(variancePrimary, item.ItemDirectTotal, actualPrimary);
                    var status = ResolveVarianceStatus(variancePrimary, itemExpenses.Count);

                    // Compute resource waste variances for APU lines with linked real consumption records
                    var itemWasteList = new List<ResourceWasteVariance>();
                    var expensesByResource = itemExpenses
                        .Where(x => x.Expense.ProjectItemResourceId.HasValue)
                        .GroupBy(x => x.Expense.ProjectItemResourceId!.Value)
                        .ToDictionary(g => g.Key, g => g.ToList());

                    foreach (var line in item.Lines)
                    {
                        if (!expensesByResource.TryGetValue(line.ResourceId, out var resExpenses) || resExpenses.Count == 0)
                        {
                            continue;
                        }

                        var netQty = MoneyRounding.RoundQuantity(item.TakeoffQuantity * line.ConsumptionPerUnit);
                        var grossQty = MoneyRounding.RoundQuantity(
                            item.TakeoffQuantity * line.ConsumptionPerUnit * (1m + (line.TheoreticalWastePercent / 100m)));
                        var theoreticalWasteQty = MoneyRounding.RoundQuantity(grossQty - netQty);

                        var actualConsumedQty = MoneyRounding.RoundQuantity(resExpenses.Sum(x => x.Expense.ActualQuantity));
                        var actualWasteQty = MoneyRounding.RoundQuantity(actualConsumedQty - netQty);
                        var actualWastePercent = netQty > 0m
                            ? MoneyRounding.Divide(actualWasteQty * 100m, netQty, MoneyRounding.AmountDecimals)
                            : 0.0000m;

                        var excessWasteDeviation = MoneyRounding.RoundQuantity(actualWasteQty - theoreticalWasteQty);

                        var resPaidPrimary = MoneyRounding.RoundMoney(resExpenses.Sum(x => x.PaidPrimary));
                        var resBudgetPrimary = MoneyRounding.RoundMoney(item.TakeoffQuantity * line.LineDirectCost);

                        var actualUnitPriceBase = actualConsumedQty > 0m
                            ? MoneyRounding.Divide(resPaidPrimary, actualConsumedQty, MoneyRounding.AmountDecimals)
                            : line.UnitPriceInBaseCurrency;

                        var excessImpactPrimary = MoneyRounding.RoundMoney(excessWasteDeviation * actualUnitPriceBase);
                        var excessImpactSecondaryAbs = MoneyRounding.RoundMoney(BudgetCalculationEngine.ConvertCurrency(
                            Math.Abs(excessImpactPrimary),
                            baseCur,
                            secCur,
                            baseCur,
                            secCur,
                            versionRate));
                        var excessImpactSecondary = excessImpactPrimary < 0m
                            ? -excessImpactSecondaryAbs
                            : excessImpactSecondaryAbs;

                        var wasteEntry = new ResourceWasteVariance(
                            item.ItemId,
                            item.Code,
                            line.ResourceId,
                            line.ResourceCode,
                            line.ResourceType,
                            line.ResourceName,
                            line.Unit,
                            netQty,
                            theoreticalWasteQty,
                            grossQty,
                            line.TheoreticalWastePercent,
                            actualConsumedQty,
                            actualWasteQty,
                            actualWastePercent,
                            excessWasteDeviation,
                            line.UnitPriceInBaseCurrency,
                            actualUnitPriceBase,
                            resBudgetPrimary,
                            resPaidPrimary,
                            excessImpactPrimary,
                            excessImpactSecondary);

                        itemWasteList.Add(wasteEntry);
                        allWasteVariances.Add(wasteEntry);
                    }

                    itemEntries.Add(new ItemVarianceEntry(
                        item.ItemId,
                        item.Code,
                        item.Name,
                        item.Unit,
                        item.TakeoffQuantity,
                        item.ItemDirectTotal,
                        item.ItemDirectTotalSecondary,
                        actualPrimary,
                        actualSecondary,
                        variancePrimary,
                        varianceSecondary,
                        variancePercent,
                        status,
                        itemExpenses.Count,
                        itemWasteList));

                    subBudgetPrimary += item.ItemDirectTotal;
                    subBudgetSecondary += item.ItemDirectTotalSecondary;
                    subActualPrimary += actualPrimary;
                    subActualSecondary += actualSecondary;
                    subExpenses += itemExpenses.Count;
                }

                subBudgetPrimary = MoneyRounding.RoundMoney(subBudgetPrimary);
                subBudgetSecondary = MoneyRounding.RoundMoney(subBudgetSecondary);
                subActualPrimary = MoneyRounding.RoundMoney(subActualPrimary);
                subActualSecondary = MoneyRounding.RoundMoney(subActualSecondary);

                var subVarPrimary = MoneyRounding.RoundMoney(subActualPrimary - subBudgetPrimary);
                var subVarSecondary = MoneyRounding.RoundMoney(subActualSecondary - subBudgetSecondary);

                subEntries.Add(new SubChapterVarianceEntry(
                    sub.SubChapterId,
                    sub.Code,
                    sub.Name,
                    subBudgetPrimary,
                    subBudgetSecondary,
                    subActualPrimary,
                    subActualSecondary,
                    subVarPrimary,
                    subVarSecondary,
                    ComputeVariancePercent(subVarPrimary, subBudgetPrimary, subActualPrimary),
                    ResolveVarianceStatus(subVarPrimary, subExpenses),
                    itemEntries));

                chBudgetPrimary += subBudgetPrimary;
                chBudgetSecondary += subBudgetSecondary;
                chActualPrimary += subActualPrimary;
                chActualSecondary += subActualSecondary;
                chExpenses += subExpenses;
            }

            chBudgetPrimary = MoneyRounding.RoundMoney(chBudgetPrimary);
            chBudgetSecondary = MoneyRounding.RoundMoney(chBudgetSecondary);
            chActualPrimary = MoneyRounding.RoundMoney(chActualPrimary);
            chActualSecondary = MoneyRounding.RoundMoney(chActualSecondary);

            var chVarPrimary = MoneyRounding.RoundMoney(chActualPrimary - chBudgetPrimary);
            var chVarSecondary = MoneyRounding.RoundMoney(chActualSecondary - chBudgetSecondary);

            chapters.Add(new ChapterVarianceEntry(
                chapter.ChapterId,
                chapter.Code,
                chapter.Name,
                chBudgetPrimary,
                chBudgetSecondary,
                chActualPrimary,
                chActualSecondary,
                chVarPrimary,
                chVarSecondary,
                ComputeVariancePercent(chVarPrimary, chBudgetPrimary, chActualPrimary),
                ResolveVarianceStatus(chVarPrimary, chExpenses),
                subEntries));

            projectBudgetPrimary += chBudgetPrimary;
            projectBudgetSecondary += chBudgetSecondary;
            projectActualPrimary += chActualPrimary;
            projectActualSecondary += chActualSecondary;
            projectExpenseCount += chExpenses;
        }

        projectBudgetPrimary = MoneyRounding.RoundMoney(projectBudgetPrimary);
        projectBudgetSecondary = MoneyRounding.RoundMoney(projectBudgetSecondary);
        projectActualPrimary = MoneyRounding.RoundMoney(projectActualPrimary);
        projectActualSecondary = MoneyRounding.RoundMoney(projectActualSecondary);

        var projectVarPrimary = MoneyRounding.RoundMoney(projectActualPrimary - projectBudgetPrimary);
        var projectVarSecondary = MoneyRounding.RoundMoney(projectActualSecondary - projectBudgetSecondary);

        var totalExcessWastePrimary = MoneyRounding.RoundMoney(
            allWasteVariances.Sum(w => w.ExcessWasteEconomicImpactPrimary));
        var totalExcessWasteSecondary = MoneyRounding.RoundMoney(
            allWasteVariances.Sum(w => w.ExcessWasteEconomicImpactSecondary));

        return new ProjectVarianceReport(
            tree.ProjectId,
            tree.BudgetVersionId,
            tree.VersionCode,
            tree.Status,
            baseCur,
            secCur,
            versionRate,
            tree.AppliedExchangeRateDate,
            projectBudgetPrimary,
            projectBudgetSecondary,
            projectActualPrimary,
            projectActualSecondary,
            projectVarPrimary,
            projectVarSecondary,
            ComputeVariancePercent(projectVarPrimary, projectBudgetPrimary, projectActualPrimary),
            ResolveVarianceStatus(projectVarPrimary, projectExpenseCount),
            totalExcessWastePrimary,
            totalExcessWasteSecondary,
            projectExpenseCount,
            chapters,
            allWasteVariances);
    }

    private static decimal ComputeVariancePercent(decimal variancePrimary, decimal budgetedPrimary, decimal actualPrimary)
    {
        if (budgetedPrimary > 0m)
        {
            return MoneyRounding.Divide(variancePrimary * 100m, budgetedPrimary, MoneyRounding.AmountDecimals);
        }

        return actualPrimary > 0m ? 100.0000m : 0.0000m;
    }

    private static string ResolveVarianceStatus(decimal variancePrimary, int expenseCount)
    {
        if (expenseCount == 0)
        {
            return "SIN_EJECUCION";
        }

        if (variancePrimary > 0m)
        {
            return "SOBRECOSTO";
        }

        if (variancePrimary < 0m)
        {
            return "AHORRO";
        }

        return "EN_PRESUPUESTO";
    }
}

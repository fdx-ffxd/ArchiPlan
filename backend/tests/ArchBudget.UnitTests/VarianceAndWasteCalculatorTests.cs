using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class VarianceAndWasteCalculatorTests
{
    [Fact]
    public void Calculate_ShouldComputeOverrunSavingsOnBudgetWasteDeviationsAndMixedCurrencyPayments()
    {
        var tenantId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var nowUtc = DateTimeOffset.UtcNow;

        var version = BudgetVersion.Create(
            tenantId,
            projectId,
            1,
            BudgetVersionType.Base,
            null,
            "ARS",
            "USD",
            nowUtc,
            null,
            1000.000000m,
            new DateOnly(2026, 12, 1),
            "MEP",
            null);

        var ch = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Albañilería", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, ch.Id, null, "R01", "R01.01", "Muros y Revoques", null, 1);

        // Item 1 (SOBRECOSTO + excess waste):
        // 100 m2 * 1 bol/m2 * (1 + 10% waste) = 110 bol @ 10,000 = 1,100,000 ARS budgeted
        var itemOverrun = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.001", "Muro cerámico", "m2", 100m, "Desc", 1);
        var cementRes = ProjectItemResource.Create(tenantId, itemOverrun.Id, null, "MAT-0001", ResourceType.Material, "Cemento", "bol", "ARS", 10_000m, 1m, 10m);

        // Item 2 (AHORRO + lower actual waste than theoretical):
        // 50 m2 * 2 bol/m2 * (1 + 10% waste) = 110 bol (Net 100, Theoretical Waste 10) @ 5,000 = 550,000 ARS budgeted
        var itemSaving = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.002", "Revoque grueso", "m2", 50m, "Desc", 2);
        var limeRes = ProjectItemResource.Create(tenantId, itemSaving.Id, null, "MAT-0002", ResourceType.Material, "Cal hidráulica", "bol", "ARS", 5_000m, 2m, 10m);

        // Item 3 (EN_PRESUPUESTO with mixed ARS + USD payments at dated exchange rates):
        // 10 m2 * 60,000 = 600,000 ARS budgeted
        var itemExact = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.003", "Pintura exterior", "m2", 10m, "Desc", 3);
        var paintRes = ProjectItemResource.Create(tenantId, itemExact.Id, null, "MAT-0003", ResourceType.Material, "Pintura", "lt", "ARS", 60_000m, 1m, 0m);

        AttachHierarchy(version, ch, sub, [
            (itemOverrun, [cementRes]),
            (itemSaving, [limeRes]),
            (itemExact, [paintRes])
        ]);

        // Expenses:
        // Item 1: consumed 125 bol (Net 100 -> Actual waste 25 = 25%, Excess waste = +15 bol) paid 1,250,000 ARS (10,000/bol) -> +150,000 excess waste impact & +150,000 overrun
        var exp1A = ActualExecutionExpense.Create(
            tenantId, projectId, version.Id, itemOverrun.Id, cementRes.Id,
            new DateOnly(2026, 12, 5), null, "Corralón A", "FC-0001", 80m, 800_000m, "ARS", 1000m, ExecutionExpenseCategory.Material, null, nowUtc);
        var exp1B = ActualExecutionExpense.Create(
            tenantId, projectId, version.Id, itemOverrun.Id, cementRes.Id,
            new DateOnly(2026, 12, 10), null, "Corralón A", "FC-0002", 45m, 450_000m, "ARS", 1000m, ExecutionExpenseCategory.Material, null, nowUtc);

        // Item 2: consumed 104 bol (Net 100 -> Actual waste 4 = 4% vs Theoretical 10 = 10%, Excess waste = -6 bol) paid 520,000 ARS (5,000/bol) -> -30,000 ahorro & -30,000 waste impact
        var exp2 = ActualExecutionExpense.Create(
            tenantId, projectId, version.Id, itemSaving.Id, limeRes.Id,
            new DateOnly(2026, 12, 8), null, "Corralón B", "FC-0010", 104m, 520_000m, "ARS", 1000m, ExecutionExpenseCategory.Material, null, nowUtc);

        // Item 3: paid in 2 currencies: ARS 330,000 (@ TC 1100 -> USD 300) + USD 225 (@ TC 1200 -> ARS 270,000) = ARS 600,000 exact!
        var exp3Ars = ActualExecutionExpense.Create(
            tenantId, projectId, version.Id, itemExact.Id, null,
            new DateOnly(2026, 12, 9), null, "Pinturería", "FC-0020", 5.5m, 330_000m, "ARS", 1100m, ExecutionExpenseCategory.ItemGlobal, null, nowUtc);
        var exp3Usd = ActualExecutionExpense.Create(
            tenantId, projectId, version.Id, itemExact.Id, null,
            new DateOnly(2026, 12, 12), null, "Importador", "FC-0021", 4.5m, 225m, "USD", 1200m, ExecutionExpenseCategory.ItemGlobal, null, nowUtc);

        var report = VarianceAndWasteCalculator.Calculate(version, [exp1A, exp1B, exp2, exp3Ars, exp3Usd]);

        // Project totals: Budgeted = 2,250,000 ARS; Actual = 1,250,000 + 520,000 + 600,000 = 2,370,000 ARS; Variance = +120,000 ARS (+5.3333%)
        report.BudgetedTotalPrimary.Should().Be(2_250_000.0000m);
        report.ActualPaidTotalPrimary.Should().Be(2_370_000.0000m);
        report.EconomicVariancePrimary.Should().Be(120_000.0000m);
        report.EconomicVariancePercent.Should().Be(5.3333m);
        report.VarianceStatus.Should().Be("SOBRECOSTO");
        report.TotalExpensesCount.Should().Be(5);

        var items = report.Chapters[0].SubChapters[0].Items;

        // Item 1: SOBRECOSTO + excess waste
        var v1 = items[0];
        v1.VarianceStatus.Should().Be("SOBRECOSTO");
        v1.EconomicVariancePrimary.Should().Be(150_000.0000m);
        var w1 = v1.ResourceWasteVariances.Single();
        w1.TheoreticalNetQuantity.Should().Be(100.0000m);
        w1.TheoreticalWasteQuantity.Should().Be(10.0000m);
        w1.ActualConsumedQuantity.Should().Be(125.0000m);
        w1.ActualWasteQuantity.Should().Be(25.0000m);
        w1.ActualWastePercent.Should().Be(25.0000m);
        w1.TheoreticalWastePercent.Should().Be(10.0000m);
        w1.ExcessWasteDeviation.Should().Be(15.0000m);
        w1.ExcessWasteEconomicImpactPrimary.Should().Be(150_000.0000m);

        // Item 2: AHORRO + lower actual waste
        var v2 = items[1];
        v2.VarianceStatus.Should().Be("AHORRO");
        v2.EconomicVariancePrimary.Should().Be(-30_000.0000m);
        var w2 = v2.ResourceWasteVariances.Single();
        w2.ActualWasteQuantity.Should().Be(4.0000m);
        w2.ActualWastePercent.Should().Be(4.0000m);
        w2.ExcessWasteDeviation.Should().Be(-6.0000m);
        w2.ExcessWasteEconomicImpactPrimary.Should().Be(-30_000.0000m);

        // Item 3: EN_PRESUPUESTO (mixed currency ARS + USD with different dated exchange rates)
        var v3 = items[2];
        v3.VarianceStatus.Should().Be("EN_PRESUPUESTO");
        v3.ActualPaidAmountPrimary.Should().Be(600_000.0000m);
        v3.ActualPaidAmountSecondary.Should().Be(525.0000m); // USD 300 + USD 225
        v3.EconomicVariancePrimary.Should().Be(0.0000m);

        // Net Excess Waste Impact across project: +150,000 - 30,000 = +120,000 ARS
        report.TotalExcessWasteImpactPrimary.Should().Be(120_000.0000m);
    }

    private static void AttachHierarchy(
        BudgetVersion version,
        ProjectChapter chapter,
        ProjectSubChapter sub,
        IEnumerable<(ProjectItem Item, ProjectItemResource[] Resources)> items)
    {
        var chaptersField = typeof(BudgetVersion).GetField("_chapters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectChapter>)chaptersField.GetValue(version)!).Add(chapter);

        var subsField = typeof(ProjectChapter).GetField("_subChapters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectSubChapter>)subsField.GetValue(chapter)!).Add(sub);

        var itemsField = typeof(ProjectSubChapter).GetField("_items", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var itemList = (List<ProjectItem>)itemsField.GetValue(sub)!;

        var resField = typeof(ProjectItem).GetField("_resources", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        foreach (var (item, resources) in items)
        {
            itemList.Add(item);
            ((List<ProjectItemResource>)resField.GetValue(item)!).AddRange(resources);
        }
    }
}

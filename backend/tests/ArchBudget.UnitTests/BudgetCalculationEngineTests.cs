using System.Reflection;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class BudgetCalculationEngineTests
{
    private static void AttachChapter(BudgetVersion version, ProjectChapter chapter)
    {
        var field = typeof(BudgetVersion).GetField("_chapters", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((List<ProjectChapter>)field.GetValue(version)!).Add(chapter);
    }

    private static void AttachSubChapter(ProjectChapter chapter, ProjectSubChapter subChapter)
    {
        var field = typeof(ProjectChapter).GetField("_subChapters", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((List<ProjectSubChapter>)field.GetValue(chapter)!).Add(subChapter);
    }

    private static void AttachItem(ProjectSubChapter subChapter, ProjectItem item)
    {
        var field = typeof(ProjectSubChapter).GetField("_items", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((List<ProjectItem>)field.GetValue(subChapter)!).Add(item);
    }

    private static void AttachResource(ProjectItem item, ProjectItemResource resource)
    {
        var field = typeof(ProjectItem).GetField("_resources", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((List<ProjectItemResource>)field.GetValue(item)!).Add(resource);
    }

    [Fact]
    public void CalculateApuLine_WithPeriodicDecimalAndFractionalWaste_ProducesExactDecimalWithoutDrift()
    {
        var oneThird = 1m / 3m;
        var (effectiveQty, lineCost) = BudgetCalculationEngine.CalculateApuLine(
            consumptionPerUnit: oneThird,
            theoreticalWastePercent: 7.5m,
            unitPriceInBaseCurrency: 300.0000m);

        // Exact: (1/3) * 1.075 = 0.358333333... -> rounded 6 decimals = 0.358333
        // Exact cost: (1/3) * 1.075 * 300 = 107.5000 exactly!
        effectiveQty.Should().Be(0.358333m);
        lineCost.Should().Be(107.5000m);
    }

    [Fact]
    public void CalculateApuLine_WithLargeMagnitudeOverTenToTheTwelve_PreservesCentExactness()
    {
        var hugeUnitPrice = 1_250_000_000_000.1234m; // > 10^12
        var (effectiveQty, lineCost) = BudgetCalculationEngine.CalculateApuLine(
            consumptionPerUnit: 2.000000m,
            theoreticalWastePercent: 10.0000m,
            unitPriceInBaseCurrency: hugeUnitPrice);

        // 2 * 1.10 = 2.2; 2.2 * 1_250_000_000_000.1234 = 2_750_000_000_000.27148 -> AwayFromZero 2 dec = .27
        effectiveQty.Should().Be(2.200000m);
        lineCost.Should().Be(2_750_000_000_000.27m);
    }

    [Fact]
    public void Calculate_ZeroTakeoffQuantityAndEmptyBudget_AvoidsDivisionByZeroAndReturnsZeroIncidences()
    {
        var tenantId = Guid.NewGuid();
        var version = BudgetVersion.Create(tenantId, Guid.NewGuid(), 1, BudgetVersionType.Base, null, "ARS", "USD", DateTimeOffset.UtcNow);
        var chapter = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Preliminares", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, chapter.Id, null, "R01", "R01.01", "Replanteo", null, 1);
        var item = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.001", "Limpieza", "m2", quantity: 0m, "", 1);
        var mat = ProjectItemResource.Create(tenantId, item.Id, null, "MAT-0001", ResourceType.Material, "Cemento", "bolsa", "ARS", 10000m, 1m, 5m);

        AttachResource(item, mat);
        AttachItem(sub, item);
        AttachSubChapter(chapter, sub);
        AttachChapter(version, chapter);

        var tree = BudgetCalculationEngine.Calculate(version);

        tree.ProjectDirectTotal.Should().Be(0m);
        tree.Chapters[0].ChapterDirectTotal.Should().Be(0m);
        tree.Chapters[0].IncidencePercent.Should().Be(0.0000m);
        tree.Chapters[0].SubChapters[0].Items[0].ItemDirectUnitCost.Should().Be(10500.0000m);
        tree.Chapters[0].SubChapters[0].Items[0].ItemDirectTotal.Should().Be(0m);
        tree.Chapters[0].SubChapters[0].Items[0].IncidencePercent.Should().Be(0.0000m);
    }

    [Fact]
    public void Calculate_DiscriminatesFourResourceTypesAggregatesUpwardAndComputesExactIncidences()
    {
        var tenantId = Guid.NewGuid();
        var version = BudgetVersion.Create(tenantId, Guid.NewGuid(), 1, BudgetVersionType.Base, null, "ARS", "USD", DateTimeOffset.UtcNow);

        var ch1 = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Obra Gruesa", null, 1);
        var sub1 = ProjectSubChapter.Create(tenantId, ch1.Id, null, "R01", "R01.01", "Mampostería", null, 1);
        var item1 = ProjectItem.Create(tenantId, sub1.Id, null, "R01.01", "R01.01.001", "Muro 18", "m2", 10.0000m, "", 1);

        // MAT: 2 * 1.10 * 100 = 220
        // MO:  1.5 * 1.00 * 200 = 300
        // EQ:  0.5 * 1.00 * 160 = 80
        // SC:  1.0 * 1.00 * 400 = 400
        // Item1 DirectUnitCost = 1000 -> Item1 DirectTotal = 10 * 1000 = 10,000
        AttachResource(item1, ProjectItemResource.Create(tenantId, item1.Id, null, "MAT-0001", ResourceType.Material, "Ladrillo", "u", "ARS", 100m, 2m, 10m));
        AttachResource(item1, ProjectItemResource.Create(tenantId, item1.Id, null, "MO-0001", ResourceType.Labor, "Albañil", "hh", "ARS", 200m, 1.5m, 0m));
        AttachResource(item1, ProjectItemResource.Create(tenantId, item1.Id, null, "EQ-0001", ResourceType.Equipment, "Mezcladora", "hm", "ARS", 160m, 0.5m, 0m));
        AttachResource(item1, ProjectItemResource.Create(tenantId, item1.Id, null, "SC-0001", ResourceType.Subcontract, "Control", "gl", "ARS", 400m, 1m, 0m));
        AttachItem(sub1, item1);
        AttachSubChapter(ch1, sub1);

        var ch2 = ProjectChapter.Create(tenantId, version.Id, null, "R02", "Terminaciones", null, 2);
        var sub2 = ProjectSubChapter.Create(tenantId, ch2.Id, null, "R02", "R02.01", "Pintura", null, 1);
        var item2 = ProjectItem.Create(tenantId, sub2.Id, null, "R02.01", "R02.01.001", "Látex", "m2", 20.0000m, "", 1);
        // MAT: 1 * 1.00 * 1000 = 1000 -> Item2 DirectTotal = 20 * 1000 = 20,000
        AttachResource(item2, ProjectItemResource.Create(tenantId, item2.Id, null, "MAT-0002", ResourceType.Material, "Pintura", "lt", "ARS", 1000m, 1m, 0m));
        AttachItem(sub2, item2);
        AttachSubChapter(ch2, sub2);

        AttachChapter(version, ch1);
        AttachChapter(version, ch2);

        // Total direct = 30,000 -> ch1 = 33.3333%, ch2 = 66.6667% (sum = 100.0000%)
        var tree = BudgetCalculationEngine.RecalculateAndApply(version);

        tree.ProjectDirectTotal.Should().Be(30000.0000m);
        tree.MaterialsDirectTotal.Should().Be(22200.0000m);
        tree.LaborDirectTotal.Should().Be(3000.0000m);
        tree.EquipmentDirectTotal.Should().Be(800.0000m);
        tree.SubcontractDirectTotal.Should().Be(4000.0000m);

        var calcCh1 = tree.Chapters[0];
        var calcItem1 = calcCh1.SubChapters[0].Items[0];
        calcItem1.MaterialsUnitCost.Should().Be(220.0000m);
        calcItem1.LaborUnitCost.Should().Be(300.0000m);
        calcItem1.EquipmentUnitCost.Should().Be(80.0000m);
        calcItem1.SubcontractUnitCost.Should().Be(400.0000m);
        calcItem1.ItemDirectUnitCost.Should().Be(1000.0000m);
        calcItem1.ItemDirectTotal.Should().Be(10000.0000m);
        calcItem1.IncidencePercent.Should().Be(33.3333m);

        var calcCh2 = tree.Chapters[1];
        calcCh2.ChapterDirectTotal.Should().Be(20000.0000m);
        calcCh2.IncidencePercent.Should().Be(66.6667m);
        MoneyRounding.RoundPercentage(calcCh1.IncidencePercent + calcCh2.IncidencePercent).Should().Be(100.0000m);

        // Verify persisted entity properties were updated deterministically
        version.DirectTotal.Should().Be(30000.0000m);
        ch1.DirectTotal.Should().Be(10000.0000m);
        sub1.DirectTotal.Should().Be(10000.0000m);
        item1.DirectUnitCost.Should().Be(1000.0000m);
        item1.DirectTotal.Should().Be(10000.0000m);
    }

    [Fact]
    public void Calculate_TwoDecimalCommercialRounding_GuaranteesQuantityTimesUnitEqualsSubtotalAndExactExplosion()
    {
        var tenantId = Guid.NewGuid();
        var version = BudgetVersion.Create(tenantId, Guid.NewGuid(), 1, BudgetVersionType.Base, null, "ARS", "USD", DateTimeOffset.UtcNow);
        var ch = ProjectChapter.Create(tenantId, version.Id, null, "R03", "Estructura", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, ch.Id, null, "R03", "R03.02", "Vigas", null, 1);
        var item = ProjectItem.Create(tenantId, sub.Id, null, "R03.02", "R03.02.005", "Viga H30", "m3", quantity: 12.35m, "", 1);

        // Fractional yield + waste that previously caused 4-dec vs 2-dec drift
        var mat = ProjectItemResource.Create(tenantId, item.Id, null, "MAT-0010", ResourceType.Material, "Hormigón", "m3", "ARS", 123_456.78m, 1.033333m, 5.25m);
        var lab = ProjectItemResource.Create(tenantId, item.Id, null, "MO-0010", ResourceType.Labor, "Oficial", "hs", "ARS", 4_321.11m, 3.333333m, 0m);

        AttachResource(item, mat);
        AttachResource(item, lab);
        AttachItem(sub, item);
        AttachSubChapter(ch, sub);
        AttachChapter(version, ch);

        var tree = BudgetCalculationEngine.Calculate(version);
        var calcItem = tree.Chapters[0].SubChapters[0].Items[0];

        calcItem.ItemDirectUnitCost.Should().Be(MoneyRounding.RoundMoney(calcItem.MaterialsUnitCost + calcItem.LaborUnitCost));
        calcItem.ItemDirectTotal.Should().Be(MoneyRounding.RoundMoney(calcItem.TakeoffQuantity * calcItem.ItemDirectUnitCost));
        (tree.MaterialsDirectTotal + tree.LaborDirectTotal + tree.EquipmentDirectTotal + tree.SubcontractDirectTotal)
            .Should().Be(tree.ProjectDirectTotal);

        var explosion = ResourceExplosionEngine.Explode(version);
        explosion.ExplodedTotalBase.Should().Be(tree.ProjectDirectTotal);
    }

    [Fact]
    public void SecondaryCurrencyAlignment_AndSnapshotHasher_UseFxConvertedTotalsAndSchedulingMetadata()
    {
        var tenantId = Guid.NewGuid();
        var version = BudgetVersion.Create(
            tenantId,
            Guid.NewGuid(),
            1,
            BudgetVersionType.Base,
            null,
            "ARS",
            "USD",
            DateTimeOffset.UtcNow,
            null,
            1_190.000000m,
            new DateOnly(2026, 12, 1),
            "CONVENIO");

        var ch = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Estructura", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, ch.Id, null, "R01", "R01.01", "Hormigón", null, 1);
        var item = ProjectItem.Create(
            tenantId,
            sub.Id,
            null,
            "R01.01",
            "R01.01.001",
            "Losa H30",
            "m2",
            quantity: 37.50m,
            "",
            1,
            officialHoursPerUnit: 0.800000m,
            helperHoursPerUnit: 0.400000m);

        var matUsd = ProjectItemResource.Create(tenantId, item.Id, null, "MAT-0001", ResourceType.Material, "Acero", "kg", "USD", 2.50m, 1.25m, 5m);
        var labArs = ProjectItemResource.Create(tenantId, item.Id, null, "MO-0001", ResourceType.Labor, "Oficial", "hs", "ARS", 4_500m, 1.20m, 0m);

        AttachResource(item, matUsd);
        AttachResource(item, labArs);
        AttachItem(sub, item);
        AttachSubChapter(ch, sub);
        AttachChapter(version, ch);

        var tree = BudgetCalculationEngine.Calculate(version);
        var calcItem = tree.Chapters[0].SubChapters[0].Items[0];

        calcItem.ItemDirectTotalSecondary.Should().Be(MoneyRounding.RoundMoney(calcItem.ItemDirectTotal / 1_190.000000m));
        (tree.MaterialsDirectTotalSecondary + tree.LaborDirectTotalSecondary + tree.EquipmentDirectTotalSecondary + tree.SubcontractDirectTotalSecondary)
            .Should().Be(tree.TotalSecondaryCurrency);

        var hashBefore = BudgetSnapshotHasher.ComputeSha256(version);
        version.UpdateWorkCalendar(9.0000m, true, new DateOnly(2027, 1, 4), DateTimeOffset.UtcNow);
        var hashAfterCalendar = BudgetSnapshotHasher.ComputeSha256(version);
        hashAfterCalendar.Should().NotBe(hashBefore);
    }
}

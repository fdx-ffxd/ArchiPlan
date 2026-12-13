using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class ResourceExplosionEngineTests
{
    [Fact]
    public void Explode_ShouldMatchProjectDirectTotalExactlyToTheCent_EvenWithPeriodicAndFractionalValues()
    {
        var tenantId = Guid.NewGuid();
        var nowUtc = DateTimeOffset.UtcNow;

        var version = BudgetVersion.Create(
            tenantId,
            Guid.NewGuid(),
            1,
            BudgetVersionType.Base,
            null,
            "ARS",
            "USD",
            nowUtc,
            null,
            1200.000000m,
            new DateOnly(2026, 12, 1),
            "MEP",
            null);

        var ch = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Obra Gruesa", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, ch.Id, null, "R01", "R01.01", "Estructura y Mampostería", null, 1);

        // Item 1: fractional takeoff 13.3333 m2 with periodic yield 1/3 and fractional waste 7.5%
        var item1 = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.001", "Muro cerámico", "m2", 13.3333m, "Desc", 1);
        var r1Mat = ProjectItemResource.Create(tenantId, item1.Id, null, "MAT-0001", ResourceType.Material, "Cemento Portland", "bol", "ARS", 12_345.6789m, 1m / 3m, 7.5000m);
        var r1Lab = ProjectItemResource.Create(tenantId, item1.Id, null, "MO-0001", ResourceType.Labor, "Oficial albañil", "hh", "ARS", 8_910.1234m, 1.250000m, 0.0000m);
        var r1Eq = ProjectItemResource.Create(tenantId, item1.Id, null, "EQ-0001", ResourceType.Equipment, "Hormigonera", "hm", "USD", 12.5000m, 0.350000m, 0.0000m);

        // Item 2: shares MAT-0001 & MO-0001 + adds SC-0001
        var item2 = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.002", "Contrapiso H°", "m2", 27.6667m, "Desc", 2);
        var r2Mat = ProjectItemResource.Create(tenantId, item2.Id, null, "MAT-0001", ResourceType.Material, "Cemento Portland", "bol", "ARS", 12_345.6789m, 0.500000m, 5.0000m);
        var r2Lab = ProjectItemResource.Create(tenantId, item2.Id, null, "MO-0001", ResourceType.Labor, "Oficial albañil", "hh", "ARS", 8_910.1234m, 0.800000m, 0.0000m);
        var r2Sc = ProjectItemResource.Create(tenantId, item2.Id, null, "SC-0001", ResourceType.Subcontract, "Bombeo H°", "m2", "ARS", 4_500.0000m, 1.000000m, 0.0000m);

        AttachHierarchy(version, ch, sub, [(item1, [r1Mat, r1Lab, r1Eq]), (item2, [r2Mat, r2Lab, r2Sc])]);

        var budgetTree = BudgetCalculationEngine.Calculate(version);
        var explosion = ResourceExplosionEngine.Explode(version);

        // MANDATORY QUADRATURE INVARIANT: SUM(Exploded Resources) == ProjectDirectTotal EXACTLY
        explosion.ExplodedTotalBase.Should().Be(budgetTree.TotalPrimaryCurrency);
        MoneyRounding.RoundCurrency(explosion.Resources.Sum(r => r.TotalCostBase))
            .Should().Be(budgetTree.TotalPrimaryCurrency);

        explosion.ExplodedTotalSecondary.Should().Be(budgetTree.TotalSecondaryCurrency);
        MoneyRounding.RoundCurrency(explosion.Resources.Sum(r => r.TotalCostSecondary))
            .Should().Be(budgetTree.TotalSecondaryCurrency);

        // Category sums must also equal ProjectDirectTotal
        var categorySum = MoneyRounding.RoundCurrency(
            explosion.MaterialsTotalBase
            + explosion.LaborTotalBase
            + explosion.EquipmentTotalBase
            + explosion.SubcontractTotalBase);
        categorySum.Should().Be(budgetTree.TotalPrimaryCurrency);

        // Verify GrossQuantity == NetQuantity + WasteQuantity and traceability for consolidated MAT-0001
        explosion.Resources.Should().HaveCount(4);
        var cement = explosion.Resources.Single(r => r.ResourceCode == "MAT-0001");
        cement.Participations.Select(p => p.ItemCode).Should().Equal("R01.01.001", "R01.01.002");
        cement.WasteQuantity.Should().BeGreaterThan(0m);
        MoneyRounding.RoundRate(cement.NetQuantity + cement.WasteQuantity).Should().Be(cement.GrossQuantity);

        // Verify Pareto descending sort & ABC class assigned
        explosion.Resources.Select(r => r.TotalCostBase).Should().BeInDescendingOrder();
        explosion.Resources[0].AbcClass.Should().Be("A");

        // Verify category filtering (MAT only)
        var matOnly = ResourceExplosionEngine.Explode(version, ResourceType.Material);
        matOnly.Resources.Should().ContainSingle(r => r.ResourceCode == "MAT-0001");
        matOnly.ExplodedTotalBase.Should().Be(explosion.MaterialsTotalBase);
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

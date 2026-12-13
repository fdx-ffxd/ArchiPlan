using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class IndirectAndFeeCalculationTests
{
    [Fact]
    public void Calculate_ShouldEvaluateDirectPercentageCumulativeSubtotalAndFixedIndirectsInExactOrder()
    {
        var (version, tenantId, nowUtc) = CreateVersionWithDirectTotal(1_000_000.0000m, exchangeRate: 1000.000000m);

        // 1. Gastos Generales: 10% sobre Directo -> 100,000.0000 (Subtotal acumulado: 1,100,000)
        var gg = IndirectCostItem.Create(
            tenantId, version.Id, "IND-01", IndirectCostCategory.GastosGenerales,
            "Gastos Generales de Obra", IndirectCostCalculationMode.PercentageOfDirect, 10.0000m, 1, nowUtc);

        // 2. Beneficio: 15% sobre Subtotal Acumulado (1,100,000) -> 165,000.0000 (Subtotal acumulado: 1,265,000)
        var ben = IndirectCostItem.Create(
            tenantId, version.Id, "IND-02", IndirectCostCategory.Beneficio,
            "Beneficio Empresario", IndirectCostCalculationMode.PercentageOfSubtotal, 15.0000m, 2, nowUtc);

        // 3. Seguro / Permisos fijos: Monto Fijo 35,000.0000 (Subtotal acumulado: 1,300,000)
        var fix = IndirectCostItem.Create(
            tenantId, version.Id, "IND-03", IndirectCostCategory.Otros,
            "Seguros y Derechos Fijos", IndirectCostCalculationMode.FixedAmount, 35_000.0000m, 3, nowUtc);

        // 4. Impuestos: 5% sobre Subtotal Acumulado (1,300,000) -> 65,000.0000 (Subtotal acumulado: 1,365,000)
        var tax = IndirectCostItem.Create(
            tenantId, version.Id, "IND-04", IndirectCostCategory.Impuestos,
            "Ingresos Brutos y Sellos", IndirectCostCalculationMode.PercentageOfSubtotal, 5.0000m, 4, nowUtc);

        AttachIndirects(version, [tax, fix, gg, ben]); // intentionally unsorted to verify ApplicationOrder sorting

        var feeConfig = ProfessionalFeeConfig.CreateDefault(tenantId, version.Id, nowUtc);
        feeConfig.Update(
            FeeCalculationMode.Percentage,
            FeeCalculationBase.DirectPlusIndirect,
            feeValue: 10.0000m, // 10% of 1,365,000 = 136,500
            ContributionCalculationMode.PercentageOfFees,
            pensionValue: 18.0000m, // 18% of 136,500 = 24,570
            ContributionCalculationMode.PercentageOfWork,
            collegeValue: 1.5000m, // 1.5% of 1,365,000 = 20,475
            clientGlobalIndirectLabel: null,
            showFeesAndContributionsInClientView: true,
            updatedAtUtc: nowUtc);
        version.AttachProfessionalFeeConfig(feeConfig);

        var summary = IndirectAndFeeCalculationEngine.RecalculateAndApply(version);

        summary.DirectTotalPrimary.Should().Be(1_000_000.0000m);
        summary.IndirectCostLines.Select(l => l.Code).Should().Equal("IND-01", "IND-02", "IND-03", "IND-04");
        summary.IndirectCostLines[0].CalculatedAmountPrimary.Should().Be(100_000.0000m);
        summary.IndirectCostLines[1].CalculatedAmountPrimary.Should().Be(165_000.0000m);
        summary.IndirectCostLines[2].CalculatedAmountPrimary.Should().Be(35_000.0000m);
        summary.IndirectCostLines[3].CalculatedAmountPrimary.Should().Be(65_000.0000m);

        summary.IndirectTotalPrimary.Should().Be(365_000.0000m);
        summary.IndirectTotalSecondary.Should().Be(365.0000m);
        summary.WorkSubtotalPrimary.Should().Be(1_365_000.0000m);

        summary.ProfessionalFeesPrimary.Should().Be(136_500.0000m);
        summary.PensionContributionPrimary.Should().Be(24_570.0000m);
        summary.CollegeContributionPrimary.Should().Be(20_475.0000m);
        summary.TotalFeesAndContributionsPrimary.Should().Be(181_545.0000m);

        summary.GrandTotalPrimary.Should().Be(1_546_545.00m);
        summary.GrandTotalSecondary.Should().Be(1_546.55m);

        // Verify persistence on entities
        version.IndirectTotalPrimary.Should().Be(365_000.00m);
        version.GrandTotalPrimary.Should().Be(1_546_545.00m);
        version.GrandTotalSecondary.Should().Be(1_546.55m);
        feeConfig.CalculatedFeesPrimary.Should().Be(136_500.0000m);
        feeConfig.CalculatedPensionPrimary.Should().Be(24_570.0000m);
        feeConfig.CalculatedCollegePrimary.Should().Be(20_475.0000m);
        feeConfig.ClientGlobalIndirectLabel.Should().Be(ProfessionalFeeConfig.DefaultClientIndirectLabel);
    }

    [Fact]
    public void Calculate_ShouldSupportDirectCostFeeBase_AndFixedGlobalFeesAndContributions()
    {
        var (version, tenantId, nowUtc) = CreateVersionWithDirectTotal(500_000.0000m, exchangeRate: 1250.000000m);

        var gg = IndirectCostItem.Create(
            tenantId, version.Id, "IND-01", IndirectCostCategory.GastosGenerales,
            "Gastos Generales", IndirectCostCalculationMode.PercentageOfDirect, 20.0000m, 1, nowUtc);
        AttachIndirects(version, [gg]);

        // Case A: Percentage of DIRECT_COST only (not including indirects) + Fixed Global contributions
        var configDirect = ProfessionalFeeConfig.CreateDefault(tenantId, version.Id, nowUtc);
        configDirect.Update(
            FeeCalculationMode.Percentage,
            FeeCalculationBase.DirectCost,
            feeValue: 8.5000m, // 8.5% of 500,000 = 42,500
            ContributionCalculationMode.FixedGlobal,
            pensionValue: 12_000.0000m,
            ContributionCalculationMode.FixedGlobal,
            collegeValue: 5_500.0000m,
            clientGlobalIndirectLabel: "Gestión Integral de Obra",
            showFeesAndContributionsInClientView: true,
            updatedAtUtc: nowUtc);
        version.AttachProfessionalFeeConfig(configDirect);

        var resA = IndirectAndFeeCalculationEngine.Calculate(version);
        resA.IndirectTotalPrimary.Should().Be(100_000.0000m);
        resA.ProfessionalFeesPrimary.Should().Be(42_500.0000m);
        resA.PensionContributionPrimary.Should().Be(12_000.0000m);
        resA.CollegeContributionPrimary.Should().Be(5_500.0000m);
        resA.GrandTotalPrimary.Should().Be(660_000.0000m);
        resA.GrandTotalSecondary.Should().Be(528.0000m); // 660,000 / 1250 = 528.0000

        // Case B: Fixed Global Fees + PercentageOfFees contributions
        configDirect.Update(
            FeeCalculationMode.FixedGlobal,
            FeeCalculationBase.DirectPlusIndirect,
            feeValue: 150_000.0000m,
            ContributionCalculationMode.PercentageOfFees,
            pensionValue: 10.0000m, // 15,000
            ContributionCalculationMode.PercentageOfFees,
            collegeValue: 5.0000m, // 7,500
            clientGlobalIndirectLabel: "Gestión Integral de Obra",
            showFeesAndContributionsInClientView: false,
            updatedAtUtc: nowUtc);

        var resB = IndirectAndFeeCalculationEngine.Calculate(version);
        resB.ProfessionalFeesPrimary.Should().Be(150_000.0000m);
        resB.PensionContributionPrimary.Should().Be(15_000.0000m);
        resB.CollegeContributionPrimary.Should().Be(7_500.0000m);
        resB.GrandTotalPrimary.Should().Be(772_500.0000m);
        resB.ShowFeesAndContributionsInClientView.Should().BeFalse();
    }

    private static (BudgetVersion Version, Guid TenantId, DateTimeOffset NowUtc) CreateVersionWithDirectTotal(
        decimal directTotal,
        decimal exchangeRate)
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
            exchangeRate,
            new DateOnly(2026, 12, 1),
            "MEP",
            null);

        var ch = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Obra", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, ch.Id, null, "R01", "R01.01", "Sub", null, 1);
        var item = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.001", "Ítem Base", "gl", 1.0000m, "Desc", 1);
        var res = ProjectItemResource.Create(tenantId, item.Id, null, "MAT-0001", ResourceType.Material, "Insumo", "gl", "ARS", directTotal, 1.000000m, 0.0000m);

        var chaptersField = typeof(BudgetVersion).GetField("_chapters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectChapter>)chaptersField.GetValue(version)!).Add(ch);

        var subsField = typeof(ProjectChapter).GetField("_subChapters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectSubChapter>)subsField.GetValue(ch)!).Add(sub);

        var itemsField = typeof(ProjectSubChapter).GetField("_items", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectItem>)itemsField.GetValue(sub)!).Add(item);

        var resField = typeof(ProjectItem).GetField("_resources", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectItemResource>)resField.GetValue(item)!).Add(res);

        return (version, tenantId, nowUtc);
    }

    private static void AttachIndirects(BudgetVersion version, IEnumerable<IndirectCostItem> items)
    {
        var field = typeof(BudgetVersion).GetField("_indirectCostItems", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<IndirectCostItem>)field.GetValue(version)!).AddRange(items);
    }
}

using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class EconomicsCalculationTests
{
    [Fact]
    public void ConvertCurrency_ShouldConvertRoundTripExactly_BetweenArsAndUsd()
    {
        const decimal rate = 1200.000000m;

        var usdFromArs = BudgetCalculationEngine.ConvertCurrency(1_200_000.0000m, "ARS", "USD", "ARS", "USD", rate);
        usdFromArs.Should().Be(1000.0000m);

        var arsBackFromUsd = BudgetCalculationEngine.ConvertCurrency(usdFromArs, "USD", "ARS", "ARS", "USD", rate);
        arsBackFromUsd.Should().Be(1_200_000.0000m);

        var arsFromUsd = BudgetCalculationEngine.ConvertCurrency(250.5000m, "USD", "ARS", "ARS", "USD", 1185.750000m);
        arsFromUsd.Should().Be(297_030.3750m);

        var usdBack = BudgetCalculationEngine.ConvertCurrency(arsFromUsd, "ARS", "USD", "ARS", "USD", 1185.750000m);
        usdBack.Should().Be(250.5000m);
    }

    [Fact]
    public void ConvertCurrency_ShouldRejectUnsupportedCurrencyOrZeroRate()
    {
        var actBadCurrency = () => BudgetCalculationEngine.ConvertCurrency(100m, "EUR", "ARS", "ARS", "USD", 1200m);
        actBadCurrency.Should().Throw<InvalidOperationException>();

        var actZeroRate = () => BudgetCalculationEngine.ConvertCurrency(100m, "USD", "ARS", "ARS", "USD", 0m);
        actZeroRate.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Calculate_ShouldConvertMixedArsAndUsdApuLines_UsingFixedVersionExchangeRate()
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
            exchangeRateId: null,
            appliedExchangeRateValue: 1200.000000m,
            appliedExchangeRateDate: new DateOnly(2026, 12, 1),
            appliedExchangeRateType: "MEP",
            appliedExchangeRateSourceNote: "MEP Test");

        var chapter = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Terminaciones", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, chapter.Id, null, "R01", "R01.01", "Pisos", null, 1);
        var item = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.001", "Porcelanato importado", "m2", 10.0000m, "Colocado", 1);

        // USD 50 * 1.10 (10% waste) = USD 55.0000 = ARS 66,000.0000 per m2
        var importedTile = ProjectItemResource.Create(
            tenantId, item.Id, null, "MAT-0001", ResourceType.Material, "Porcelanato rectificado", "m2", "USD", 50.0000m, 1.000000m, 10.0000m);

        // ARS 24,000 * 1.00 = ARS 24,000.0000 = USD 20.0000 per m2
        var labor = ProjectItemResource.Create(
            tenantId, item.Id, null, "MO-0001", ResourceType.Labor, "Colocación oficial", "m2", "ARS", 24_000.0000m, 1.000000m, 0.0000m);

        AttachHierarchy(version, chapter, sub, item, [importedTile, labor]);

        var tree = BudgetCalculationEngine.Calculate(version, displayCurrencyCode: "USD");

        tree.DisplayCurrencyCode.Should().Be("USD");
        tree.AppliedExchangeRateValue.Should().Be(1200.000000m);
        tree.AppliedExchangeRateDate.Should().Be(new DateOnly(2026, 12, 1));
        tree.AppliedExchangeRateType.Should().Be("MEP");

        var calcItem = tree.Chapters[0].SubChapters[0].Items[0];
        calcItem.ItemDirectUnitCost.Should().Be(90_000.0000m);
        calcItem.ItemDirectUnitCostSecondary.Should().Be(75.0000m);
        calcItem.ItemDirectTotal.Should().Be(900_000.0000m);
        calcItem.ItemDirectTotalSecondary.Should().Be(750.0000m);

        tree.TotalPrimaryCurrency.Should().Be(900_000.0000m);
        tree.TotalSecondaryCurrency.Should().Be(750.0000m);
        tree.MaterialsDirectTotal.Should().Be(660_000.0000m);
        tree.MaterialsDirectTotalSecondary.Should().Be(550.0000m);
        tree.LaborDirectTotal.Should().Be(240_000.0000m);
        tree.LaborDirectTotalSecondary.Should().Be(200.0000m);
    }

    [Fact]
    public void IndexationCalculator_ShouldCalculateExactSixDecimalFactor_AndRespectScopeAndCurrency()
    {
        var factor = IndexationCalculator.CalculateFactor(100.000000m, 114.693496m);
        factor.Should().Be(1.146935m);

        var periodicFactor = IndexationCalculator.CalculateFactor(300.000000m, 400.000000m);
        periodicFactor.Should().Be(1.333333m);

        var monthlyVar = IndexationCalculator.CalculateMonthlyVariationPercent(100.000000m, 102.450000m);
        monthlyVar.Should().Be(2.4500m);

        var tenantId = Guid.NewGuid();
        var nowUtc = DateTimeOffset.UtcNow;
        var version = BudgetVersion.Create(
            tenantId, Guid.NewGuid(), 1, BudgetVersionType.Base, null, "ARS", "USD", nowUtc,
            null, 1000.000000m, new DateOnly(2026, 12, 1), "OFICIAL", null);

        var chapter = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Obra", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, chapter.Id, null, "R01", "R01.01", "Sub", null, 1);
        var item = ProjectItem.Create(tenantId, sub.Id, null, "R01.01", "R01.01.001", "Item", "m2", 10.0000m, "Desc", 1);

        var matArs = ProjectItemResource.Create(tenantId, item.Id, null, "MAT-0001", ResourceType.Material, "Cemento", "bol", "ARS", 10_000.0000m, 1m, 0m);
        var labArs = ProjectItemResource.Create(tenantId, item.Id, null, "MO-0001", ResourceType.Labor, "Oficial", "hs", "ARS", 8_000.0000m, 1m, 0m);
        var matUsd = ProjectItemResource.Create(tenantId, item.Id, null, "MAT-0002", ResourceType.Material, "Insumo USD", "un", "USD", 20.0000m, 1m, 0m);

        AttachHierarchy(version, chapter, sub, item, [matArs, labArs, matUsd]);

        var baseIdx = PriceIndexRecord.Create(null, PriceIndexType.ICC, 2026, 10, 100.000000m, 2.0m, "CAC", nowUtc);
        var targetIdx = PriceIndexRecord.Create(null, PriceIndexType.ICC, 2026, 12, 110.000000m, 5.0m, "CAC", nowUtc);

        // Dry-run LABOR_ONLY must NOT mutate resources
        var preview = IndexationCalculator.EvaluateOrApply(version, baseIdx, targetIdx, IndexationTargetScope.LaborOnly, apply: false);
        preview.Applied.Should().BeFalse();
        preview.Factor.Should().Be(1.100000m);
        preview.AffectedResourcesCount.Should().Be(1);
        preview.SkippedResourcesCount.Should().Be(2);
        preview.OldDirectTotalPrimary.Should().Be(380_000.0000m); // (10k + 8k + 20k) * 10
        preview.NewDirectTotalPrimary.Should().Be(388_000.0000m); // lab +800 * 10 = +8,000
        labArs.UnitPrice.Should().Be(8_000.0000m);

        // Apply ALL_LOCAL: updates MAT-0001 (ARS) and MO-0001 (ARS), NEVER MAT-0002 (USD)
        var applied = IndexationCalculator.EvaluateOrApply(version, baseIdx, targetIdx, IndexationTargetScope.AllLocalCurrency, apply: true);
        applied.Applied.Should().BeTrue();
        applied.AffectedResourcesCount.Should().Be(2);
        applied.SkippedResourcesCount.Should().Be(1);
        matArs.UnitPrice.Should().Be(11_000.0000m);
        labArs.UnitPrice.Should().Be(8_800.0000m);
        matUsd.UnitPrice.Should().Be(20.0000m);
        version.DirectTotal.Should().Be(398_000.0000m);
        version.DirectTotalSecondary.Should().Be(398.0000m);
    }

    [Fact]
    public void EconomicSqlBatchParser_ShouldParseValidStatements_AndRejectUnsafeSql()
    {
        var validSql = """
            -- Export script
            BEGIN;
            INSERT INTO exchange_rates (base_currency, quote_currency, effective_date, rate, rate_type, source_note) VALUES ('ARS', 'USD', '2026-12-15', 1215.500000, 'MEP', 'Cierre MEP') ON CONFLICT (tenant_id, base_currency, quote_currency, effective_date, rate_type) DO UPDATE SET rate = EXCLUDED.rate, source_note = EXCLUDED.source_note;
            INSERT INTO price_index_records (index_type, period_year, period_month, index_value, monthly_variation_percent, source) VALUES ('ICC', 2027, 1, 118.250000, 3.1000, 'CAC') ON CONFLICT (tenant_id, index_type, period_year, period_month) DO UPDATE SET index_value = EXCLUDED.index_value, monthly_variation_percent = EXCLUDED.monthly_variation_percent, source = EXCLUDED.source;
            COMMIT;
            """;

        var parsed = EconomicSqlBatchParser.Parse(validSql);
        parsed.Errors.Should().BeEmpty();
        parsed.ExchangeRates.Should().ContainSingle();
        parsed.ExchangeRates[0].Rate.Should().Be(1215.500000m);
        parsed.ExchangeRates[0].EffectiveDate.Should().Be(new DateOnly(2026, 12, 15));
        parsed.PriceIndices.Should().ContainSingle();
        parsed.PriceIndices[0].IndexType.Should().Be(PriceIndexType.ICC);
        parsed.PriceIndices[0].IndexValue.Should().Be(118.250000m);

        var malicious = "DROP TABLE exchange_rates; DELETE FROM users;";
        var rejected = EconomicSqlBatchParser.Parse(malicious);
        rejected.Errors.Should().NotBeEmpty();
    }

    private static void AttachHierarchy(
        BudgetVersion version,
        ProjectChapter chapter,
        ProjectSubChapter sub,
        ProjectItem item,
        IEnumerable<ProjectItemResource> resources)
    {
        var chaptersField = typeof(BudgetVersion).GetField("_chapters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectChapter>)chaptersField.GetValue(version)!).Add(chapter);

        var subsField = typeof(ProjectChapter).GetField("_subChapters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectSubChapter>)subsField.GetValue(chapter)!).Add(sub);

        var itemsField = typeof(ProjectSubChapter).GetField("_items", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectItem>)itemsField.GetValue(sub)!).Add(item);

        var resField = typeof(ProjectItem).GetField("_resources", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((List<ProjectItemResource>)resField.GetValue(item)!).AddRange(resources);
    }
}

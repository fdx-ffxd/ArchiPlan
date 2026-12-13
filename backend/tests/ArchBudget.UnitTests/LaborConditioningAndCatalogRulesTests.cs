using System.Text.Json;
using ArchBudget.Application.Catalog;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class LaborConditioningAndCatalogRulesTests
{
    private static readonly JsonSerializerOptions CaseInsensitiveJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };
    [Fact]
    public void LaborTradeCatalog_ContainsExactly22CanonicalTrades()
    {
        string[] expected =
        [
            "ALBANILERIA",
            "HORMIGON_ARMADO",
            "MOVIMIENTO_SUELOS",
            "STEEL_FRAMING",
            "ESTRUCTURA_METALICA",
            "CARPINTERIA_MADERA",
            "OBRA_SECA",
            "CUBIERTAS_ZINGUERIA",
            "REVOQUES_YESERIA",
            "PISOS_REVESTIMIENTOS",
            "CARPINTERIA_ABERTURAS",
            "VIDRIERIA",
            "PINTURA",
            "ELECTRICIDAD",
            "SANITARIA",
            "GAS_MATRICULADO",
            "CLIMATIZACION",
            "PAISAJISMO_JARDINERIA",
            "RIEGO_AUTOMATIZADO",
            "MOBILIARIO_EQUIPAMIENTO",
            "MARMOLERIA",
            "LIMPIEZA_VARIOS"
        ];

        LaborTradeCatalog.AllCodes.Should().HaveCount(22);
        LaborTradeCatalog.AllCodes.Should().BeEquivalentTo(expected);
        Enum.GetValues<LaborTrade>().Should().HaveCount(22);

        LaborTradeCatalog.NormalizeRequired("hormigon_armado").Should().Be("HORMIGON_ARMADO");
        LaborTradeCatalog.NormalizeRequired("GasMatriculado").Should().Be("GAS_MATRICULADO");

        Action invalid = () => LaborTradeCatalog.NormalizeRequired("TRABAJO_DESCONOCIDO");
        invalid.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("m2", "m2")]
    [InlineData("M3", "m3")]
    [InlineData(" m ", "m")]
    [InlineData("KG", "kg")]
    [InlineData("u", "u")]
    [InlineData("GL", "gl")]
    [InlineData("hs", "hs")]
    [InlineData("JNAL", "jnal")]
    public void UnitOfMeasure_NormalizesAllEightCanonicalUnits(string input, string expected)
    {
        UnitOfMeasure.AllowedUnits.Should().HaveCount(8);
        UnitOfMeasure.IsValid(input).Should().BeTrue();
        UnitOfMeasure.Normalize(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ml")]
    [InlineData("un")]
    [InlineData("bolsa")]
    [InlineData("lt")]
    [InlineData("ton")]
    public void UnitOfMeasure_RejectsNonCanonicalUnits(string invalidUnit)
    {
        UnitOfMeasure.IsValid(invalidUnit).Should().BeFalse();
        Action act = () => UnitOfMeasure.Normalize(invalidUnit);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void EffectiveLaborHoursPerUnit_CalculatesDeterministicallyWithAwayFromZeroRounding()
    {
        var item = CatalogItem.Create(
            tenantId: null,
            subChapterId: Guid.NewGuid(),
            parentSubChapterCode: "R01.01",
            code: "R01.01.001",
            name: "Mampostería ladrillo hueco 18 cm",
            unit: "m2",
            technicalDescription: "Muro portante en planta alta",
            sortOrder: 1,
            sourceReferenceCode: "5.01",
            laborTrade: "ALBANILERIA",
            crewComposition: "1 Oficial Albañil + 1 Ayudante",
            standardLaborHoursPerUnit: 1.155555m,
            laborConditioningFactor: 1.250000m,
            laborConditioningNotes: "Trabajo en altura con andamio tubular",
            requiredEquipmentNotes: "Andamio tubular certificado");

        // 1.155555 * 1.25 = 1.44444375 -> rounds away from zero at 6 decimals to 1.444444
        item.EffectiveLaborHoursPerUnit.Should().Be(1.444444m);
        item.CalculateEffectiveLaborHoursPerUnit().Should().Be(1.444444m);
        item.SourceReferenceCode.Should().Be("5.01");
        item.LaborTrade.Should().Be("ALBANILERIA");

        Action negativeHours = () => CatalogItem.Create(
            null, Guid.NewGuid(), "R01.01", "R01.01.002", "Negativo", "m2", "", 2,
            standardLaborHoursPerUnit: -0.5m);
        negativeHours.Should().Throw<ArgumentOutOfRangeException>();

        Action lowFactor = () => CatalogItem.Create(
            null, Guid.NewGuid(), "R01.01", "R01.01.003", "Factor bajo", "m2", "", 3,
            laborConditioningFactor: 0.099999m);
        lowFactor.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void BudgetCalculationEngine_HandlesStructuralItemsWithoutApuOrZeroPricesDeterministically()
    {
        var tenantId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var version = BudgetVersion.Create(
            tenantId, projectId, 1, BudgetVersionType.Base, null, "ARS", "USD", now,
            appliedExchangeRateValue: 1200.000000m, appliedExchangeRateDate: new DateOnly(2026, 10, 1));
        var chapter = ProjectChapter.Create(tenantId, version.Id, null, "R01", "Preliminares", null, 1);
        var sub = ProjectSubChapter.Create(tenantId, chapter.Id, null, "R01", "R01.01", "Obrador", null, 1);

        var structuralNoApu = ProjectItem.Create(
            tenantId, sub.Id, null, "R01.01", "R01.01.001",
            "Cerco de obra estructural sin precios", "m", 45.0000m,
            "Ítem estructural para cotización posterior", 1,
            sourceReferenceCode: "1.01",
            laborTrade: "ALBANILERIA",
            crewComposition: "1 Oficial + 1 Ayudante",
            standardLaborHoursPerUnit: 0.850000m,
            laborConditioningFactor: 1.100000m);

        var zeroPriceItem = ProjectItem.Create(
            tenantId, sub.Id, null, "R01.01", "R01.01.002",
            "Ítem con insumo precio cero", "m2", 120.0000m,
            "Insumo estructural pendiente de precio", 2,
            laborTrade: "HORMIGON_ARMADO",
            standardLaborHoursPerUnit: 2.000000m,
            laborConditioningFactor: 1.000000m);

        var zeroPriceResource = ProjectItemResource.Create(
            tenantId, zeroPriceItem.Id, null, "MO-0001", ResourceType.Labor,
            "Oficial armador", "hs", "ARS", 0.0000m, 2.000000m, 0.0000m);

        AttachPrivateList(version, "_chapters", chapter);
        AttachPrivateList(chapter, "_subChapters", sub);
        AttachPrivateList(sub, "_items", structuralNoApu);
        AttachPrivateList(sub, "_items", zeroPriceItem);
        AttachPrivateList(zeroPriceItem, "_resources", zeroPriceResource);

        var calculated = BudgetCalculationEngine.Calculate(version);

        calculated.ProjectDirectTotal.Should().Be(0.0000m);
        calculated.TotalPrimaryCurrency.Should().Be(0.0000m);
        calculated.TotalSecondaryCurrency.Should().Be(0.0000m);
        calculated.Chapters.Should().ContainSingle();
        calculated.Chapters[0].IncidencePercent.Should().Be(0.0000m);

        var items = calculated.Chapters[0].SubChapters[0].Items;
        items.Should().HaveCount(2);
        items[0].ItemDirectUnitCost.Should().Be(0.0000m);
        items[0].ItemDirectTotal.Should().Be(0.0000m);
        items[0].IncidencePercent.Should().Be(0.0000m);
        items[0].Lines.Should().BeEmpty();
        items[0].EffectiveLaborHoursPerUnit.Should().Be(0.935000m);

        items[1].ItemDirectUnitCost.Should().Be(0.0000m);
        items[1].ItemDirectTotal.Should().Be(0.0000m);
        items[1].Lines.Should().ContainSingle(l => l.EffectiveQuantity == 2.000000m && l.LineDirectCost == 0.0000m);

        var financials = IndirectAndFeeCalculationEngine.Calculate(version);
        financials.GrandTotalPrimary.Should().Be(0.0000m);
    }

    [Fact]
    public void CatalogJsonSchemaValidator_IsBackwardCompatibleWithLegacyV1AndValidatesNewLaborFields()
    {
        // Legacy v1.0 JSON omitting all 7 new labor conditioning properties
        const string legacyJson = """
            {
              "schemaVersion": "1.0",
              "exportedAtUtc": "2026-10-01T00:00:00Z",
              "scope": "global",
              "resources": [],
              "templates": [
                {
                  "typology": "HUMEDA",
                  "code": "HUMEDA",
                  "name": "Obra Húmeda",
                  "description": "Legacy v1.0",
                  "chapters": [
                    {
                      "code": "R01",
                      "name": "Preliminares",
                      "description": null,
                      "sortOrder": 1,
                      "subChapters": [
                        {
                          "code": "R01.01",
                          "name": "Replanteo",
                          "description": null,
                          "sortOrder": 1,
                          "items": [
                            {
                              "code": "R01.01.001",
                              "name": "Limpieza de terreno",
                              "unit": "m2",
                              "technicalDescription": "Sin precios precargados",
                              "sortOrder": 1,
                              "resources": []
                            }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;

        var deserializedLegacy = JsonSerializer.Deserialize<CatalogExportDocument>(
            legacyJson,
            CaseInsensitiveJsonOptions);

        var legacyErrors = CatalogJsonSchemaValidator.Validate(deserializedLegacy);
        legacyErrors.Should().BeEmpty();

        // Invalid unit, invalid laborTrade, negative hours, low conditioning factor
        var invalidDoc = new CatalogExportDocument(
            "1.0",
            DateTimeOffset.UtcNow,
            "global",
            [],
            [
                new CatalogExportTemplateEntry(
                    "HUMEDA",
                    "HUMEDA",
                    "Obra Húmeda",
                    "Test",
                    [
                        new CatalogExportChapterEntry(
                            "R01",
                            "Preliminares",
                            null,
                            1,
                            [
                                new CatalogExportSubChapterEntry(
                                    "R01.01",
                                    "Replanteo",
                                    null,
                                    1,
                                    [
                                        new CatalogExportItemEntry(
                                            "R01.01.001",
                                            "Ítem inválido",
                                            "ml",
                                            "",
                                            1,
                                            [],
                                            SourceReferenceCode: "1.01",
                                            LaborTrade: "GREMIO_INEXISTENTE",
                                            CrewComposition: "1 Oficial",
                                            StandardLaborHoursPerUnit: -1.0m,
                                            LaborConditioningFactor: 0.05m)
                                    ])
                            ])
                    ])
            ]);

        var invalidErrors = CatalogJsonSchemaValidator.Validate(invalidDoc);
        invalidErrors.Should().Contain(e => e.Contains("unidad", StringComparison.OrdinalIgnoreCase));
        invalidErrors.Should().Contain(e => e.Contains("laborTrade", StringComparison.OrdinalIgnoreCase));
        invalidErrors.Should().Contain(e => e.Contains("standardLaborHoursPerUnit", StringComparison.OrdinalIgnoreCase));
        invalidErrors.Should().Contain(e => e.Contains("laborConditioningFactor", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CatalogSqlExporterAndParser_RoundTripsItemLaborConditioningFieldsSafely()
    {
        var item = CatalogItem.Create(
            null,
            Guid.NewGuid(),
            "R02.01",
            "R02.01.001",
            "Excavación manual de zanjas",
            "m3",
            "Zanjeo hasta 1.20 m",
            1,
            sourceReferenceCode: "2.01",
            laborTrade: "MOVIMIENTO_SUELOS",
            crewComposition: "2 Ayudantes",
            standardLaborHoursPerUnit: 2.400000m,
            laborConditioningFactor: 1.150000m,
            laborConditioningNotes: "Terreno compacto con napa alta",
            requiredEquipmentNotes: "Bomba achique y entibado");

        var sql = CatalogSqlExporter.GenerateScript(
            [],
            [("HUMEDA", item)],
            "global",
            new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero));

        var parsed = SafeCatalogSqlParser.Parse(sql);

        parsed.IsValid.Should().BeTrue();
        parsed.Errors.Should().BeEmpty();
        parsed.ItemCommands.Should().ContainSingle();

        var cmd = parsed.ItemCommands[0];
        cmd.Kind.Should().Be(SafeSqlCommandKind.UpdateItemLaborConditioning);
        cmd.TemplateCode.Should().Be("HUMEDA");
        cmd.ItemCode.Should().Be("R02.01.001");
        cmd.SourceReferenceCode.Should().Be("2.01");
        cmd.LaborTrade.Should().Be("MOVIMIENTO_SUELOS");
        cmd.CrewComposition.Should().Be("2 Ayudantes");
        cmd.StandardLaborHoursPerUnit.Should().Be(2.400000m);
        cmd.LaborConditioningFactor.Should().Be(1.150000m);
        cmd.LaborConditioningNotes.Should().Be("Terreno compacto con napa alta");
        cmd.RequiredEquipmentNotes.Should().Be("Bomba achique y entibado");
    }

    private static void AttachPrivateList<TParent, TChild>(TParent parent, string fieldName, TChild child)
    {
        var field = typeof(TParent).GetField(
            fieldName,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var list = (List<TChild>)field.GetValue(parent)!;
        list.Add(child);
    }
}

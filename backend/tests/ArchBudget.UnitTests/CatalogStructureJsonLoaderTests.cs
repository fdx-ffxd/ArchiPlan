using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Infrastructure.Persistence.Seeding;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class CatalogStructureJsonLoaderTests
{
    [Fact]
    public void LoadAll_LoadsAndValidatesAllFivePackagedJsonDatasetsWithExactCounts()
    {
        var docs = CatalogStructureJsonLoader.LoadAll();

        docs.Should().HaveCount(5);
        docs.Should().OnlyContain(d =>
            d.SchemaVersion == CatalogStructureJsonLoader.ExpectedSchemaVersion
            && !d.IncludesPrices);

        var byCode = docs.ToDictionary(d => d.Template.Code, StringComparer.Ordinal);
        AssertDatasetCounts(byCode["HUMEDA"], expectedChapters: 21, expectedSubChapters: 40, expectedItems: 170, expectedChapterDeps: 41, expectedItemDeps: 41);
        AssertDatasetCounts(byCode["METAL"], expectedChapters: 14, expectedSubChapters: 20, expectedItems: 69, expectedChapterDeps: 23, expectedItemDeps: 20);
        AssertDatasetCounts(byCode["MADERA"], expectedChapters: 14, expectedSubChapters: 14, expectedItems: 60, expectedChapterDeps: 21, expectedItemDeps: 6);
        AssertDatasetCounts(byCode["PAISAJISMO"], expectedChapters: 11, expectedSubChapters: 15, expectedItems: 53, expectedChapterDeps: 20, expectedItemDeps: 12);
        AssertDatasetCounts(byCode["INTERIORISMO"], expectedChapters: 12, expectedSubChapters: 14, expectedItems: 56, expectedChapterDeps: 24, expectedItemDeps: 4);

        docs.Sum(d => d.ChapterDependencies.Count).Should().Be(129);
        docs.Sum(d => d.ItemDependencies.Count).Should().Be(83);

        var allItems = docs
            .SelectMany(d => d.Chapters)
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .ToList();

        allItems.Should().HaveCount(408);
        allItems.Should().OnlyContain(i =>
            UnitOfMeasure.IsValid(i.UnitOfMeasure)
            && LaborTradeCatalog.IsValid(i.LaborTrade)
            && i.StandardLaborHoursPerUnit > 0m
            && i.LaborConditioningFactor >= 1.000000m
            && (i.OfficialHoursPerUnit + i.HelperHoursPerUnit) > 0m
            && i.RecommendedMaxCrews >= 1);
    }

    [Theory]
    [InlineData("2.0-catalog-structure", "false", "m2", "ALBANILERIA", "1.0", "1.0", "schemaVersion")]
    [InlineData("3.0-catalog-scheduling", "true", "m2", "ALBANILERIA", "1.0", "1.0", "includesPrices")]
    [InlineData("3.0-catalog-scheduling", "false", "ml", "ALBANILERIA", "1.0", "1.0", "Unidad de medida")]
    [InlineData("3.0-catalog-scheduling", "false", "m2", "OFICIO_INVALIDO", "1.0", "1.0", "Especialidad")]
    [InlineData("3.0-catalog-scheduling", "false", "m2", "ALBANILERIA", "0", "1.0", "standardLaborHoursPerUnit")]
    [InlineData("3.0-catalog-scheduling", "false", "m2", "ALBANILERIA", "1.0", "0.95", "laborConditioningFactor")]
    public void ParseAndValidate_RejectsInvalidSchemaOrItemConstraints(
        string schemaVersion,
        string includesPrices,
        string unit,
        string laborTrade,
        string hours,
        string factor,
        string expectedErrorFragment)
    {
        var json = $$"""
            {
              "schemaVersion": "{{schemaVersion}}",
              "includesPrices": {{includesPrices}},
              "template": { "code": "HUMEDA", "name": "Obra Húmeda", "description": "Test" },
              "chapters": [
                {
                  "code": "R01",
                  "name": "Preliminares",
                  "sortOrder": 1,
                  "subChapters": [
                    {
                      "code": "R01.01",
                      "name": "Replanteo",
                      "sortOrder": 1,
                      "items": [
                        {
                          "code": "R01.01.001",
                          "name": "Limpieza",
                          "unitOfMeasure": "{{unit}}",
                          "laborTrade": "{{laborTrade}}",
                          "crewComposition": "1 Oficial",
                          "standardLaborHoursPerUnit": {{hours}},
                          "laborConditioningFactor": {{factor}},
                          "laborConditioningNotes": "",
                          "requiredEquipmentNotes": ""
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;

        Action act = () => CatalogStructureJsonLoader.ParseAndValidate(json, "invalid.json");

        act.Should().Throw<Exception>()
            .Which.Message.Should().Contain(expectedErrorFragment);
    }

    private static void AssertDatasetCounts(
        CatalogStructureDocumentData doc,
        int expectedChapters,
        int expectedSubChapters,
        int expectedItems,
        int expectedChapterDeps,
        int expectedItemDeps)
    {
        doc.Chapters.Should().HaveCount(expectedChapters);
        doc.Chapters.SelectMany(c => c.SubChapters).Should().HaveCount(expectedSubChapters);
        doc.Chapters.SelectMany(c => c.SubChapters).SelectMany(s => s.Items).Should().HaveCount(expectedItems);
        doc.ChapterDependencies.Should().HaveCount(expectedChapterDeps);
        doc.ItemDependencies.Should().HaveCount(expectedItemDeps);
    }
}

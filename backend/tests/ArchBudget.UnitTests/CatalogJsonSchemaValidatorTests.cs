using ArchBudget.Application.Catalog;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class CatalogJsonSchemaValidatorTests
{
    [Fact]
    public void Validate_WhenDocumentMatchesSchemaV1_ReturnsNoErrors()
    {
        var doc = new CatalogExportDocument(
            SchemaVersion: "1.0",
            ExportedAtUtc: DateTimeOffset.UtcNow,
            Scope: "global",
            Resources:
            [
                new CatalogExportResourceEntry(
                    "MAT-0001",
                    "Material",
                    "Cemento Portland 50 kg",
                    "bolsa",
                    "ARS",
                    12500.5000m,
                    new DateOnly(2026, 12, 1))
            ],
            Templates: []);

        var errors = CatalogJsonSchemaValidator.Validate(doc);

        errors.Should().BeEmpty();
    }

    [Fact]
    public void Validate_WhenSchemaVersionWrongOrDuplicatesOrNegativePrice_ReturnsErrors()
    {
        var invalidDoc = new CatalogExportDocument(
            SchemaVersion: "2.0",
            ExportedAtUtc: DateTimeOffset.UtcNow,
            Scope: "global",
            Resources:
            [
                new CatalogExportResourceEntry("MAT-0001", "Material", "Cemento", "bolsa", "ARS", -10m, new DateOnly(2026, 12, 1)),
                new CatalogExportResourceEntry("MAT-0001", "Material", "Duplicado", "bolsa", "INVALID", 100m, new DateOnly(2026, 12, 1))
            ],
            Templates: []);

        var errors = CatalogJsonSchemaValidator.Validate(invalidDoc);

        errors.Should().Contain(e => e.Contains("schemaVersion", StringComparison.OrdinalIgnoreCase));
        errors.Should().Contain(e => e.Contains("duplicado", StringComparison.OrdinalIgnoreCase));
        errors.Should().Contain(e => e.Contains("negativo", StringComparison.OrdinalIgnoreCase));
    }
}

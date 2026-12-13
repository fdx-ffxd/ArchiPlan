using ArchBudget.Application.Catalog;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class SafeCatalogSqlParserTests
{
    [Fact]
    public void Parse_ValidExportedUpsertAndPriceUpdateStatements_Succeeds()
    {
        var sql = """
            -- Actualización periódica de precios
            BEGIN;
            INSERT INTO catalog_resources (code, type, name, unit, currency_code, unit_price, effective_date) VALUES ('MAT-0001', 'Material', 'Cemento Portland 50 kg', 'bolsa', 'ARS', 13250.5000, '2026-12-12') ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name, unit = EXCLUDED.unit, currency_code = EXCLUDED.currency_code, unit_price = EXCLUDED.unit_price, effective_date = EXCLUDED.effective_date;
            UPDATE catalog_resources SET unit_price = 7400.2500, effective_date = '2026-12-12', currency_code = 'ARS' WHERE code = 'MO-0001';
            COMMIT;
            """;

        var result = SafeCatalogSqlParser.Parse(sql);

        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
        result.Commands.Should().HaveCount(2);
        result.Commands[0].Kind.Should().Be(SafeSqlCommandKind.UpsertResource);
        result.Commands[0].Code.Should().Be("MAT-0001");
        result.Commands[0].Type.Should().Be(ResourceType.Material);
        result.Commands[0].UnitPrice.Should().Be(13250.5000m);
        result.Commands[1].Kind.Should().Be(SafeSqlCommandKind.UpdatePrice);
        result.Commands[1].Code.Should().Be("MO-0001");
        result.Commands[1].UnitPrice.Should().Be(7400.2500m);
    }

    [Theory]
    [InlineData("DROP TABLE catalog_resources;")]
    [InlineData("DELETE FROM catalog_resources WHERE code = 'MAT-0001';")]
    [InlineData("TRUNCATE TABLE users;")]
    [InlineData("UPDATE users SET role = 'Admin' WHERE email = 'x@y.com';")]
    [InlineData("SELECT * FROM catalog_resources UNION SELECT * FROM users;")]
    public void Parse_UnsafeOrDisallowedSql_IsStrictlyRejected(string maliciousSql)
    {
        var result = SafeCatalogSqlParser.Parse(maliciousSql);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().NotBeEmpty();
    }
}

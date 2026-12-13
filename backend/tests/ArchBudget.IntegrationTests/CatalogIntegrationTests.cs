using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Catalog;
using ArchBudget.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace ArchBudget.IntegrationTests;

public sealed class CatalogIntegrationTests
{
    private static async Task<(WebApplicationFactory<Program> Factory, SqliteConnection? Sqlite)> CreateFactoryAsync()
    {
        var postgresConnection = Environment.GetEnvironmentVariable("ARCHBUDGET_TEST_POSTGRES_CONNECTION");
        SqliteConnection? sqliteConnection = null;

        if (string.IsNullOrWhiteSpace(postgresConnection))
        {
            sqliteConnection = new SqliteConnection("DataSource=:memory:");
            await sqliteConnection.OpenAsync();
        }

        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<DbContextOptions<ArchBudgetDbContext>>();
                    services.RemoveAll<ArchBudgetDbContext>();

                    if (!string.IsNullOrWhiteSpace(postgresConnection))
                    {
                        services.AddDbContext<ArchBudgetDbContext>(options =>
                            options.UseNpgsql(postgresConnection));
                    }
                    else
                    {
                        services.AddDbContext<ArchBudgetDbContext>(options =>
                            options.UseSqlite(sqliteConnection!));
                    }
                });
            });

        await TestDatabaseInitializer.ResetAndSeedAsync(factory.Services);

        return (factory, sqliteConnection);
    }

    private static async Task<string> LoginTokenAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<AuthTokenResponse>();
        return payload!.AccessToken;
    }

    [Fact]
    public async Task Seeder_PopulatesAllFiveArchitecturalPresetsWithStructuralHierarchyAndNoPreloadedPrices()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var token = await LoginTokenAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var templatesResponse = await client.GetAsync(new Uri("/api/catalog/templates", UriKind.Relative));
        templatesResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var templates = await templatesResponse.Content.ReadFromJsonAsync<List<CatalogTemplateSummaryDto>>();
        templates.Should().NotBeNull();
        templates!.Select(t => t.Code).Should().BeEquivalentTo(["HUMEDA", "MADERA", "METAL", "PAISAJISMO", "INTERIORISMO"]);

        var humeda = templates!.Single(t => t.Code == "HUMEDA");
        humeda.ChapterCount.Should().Be(21);
        humeda.ItemCount.Should().Be(170);

        var treeResponse = await client.GetAsync(new Uri($"/api/catalog/templates/{humeda.Id}/tree", UriKind.Relative));
        treeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var tree = await treeResponse.Content.ReadFromJsonAsync<CatalogTemplateTreeDto>();
        tree!.Chapters.Should().HaveCount(21);
        tree.Chapters.SelectMany(c => c.SubChapters).Should().HaveCount(40);
        var allItems = tree.Chapters.SelectMany(c => c.SubChapters).SelectMany(s => s.Items).ToList();
        allItems.Should().HaveCount(170);
        allItems.Should().OnlyContain(item =>
            item.Resources.Count == 0
            && item.StandardLaborHoursPerUnit > 0m
            && item.LaborConditioningFactor >= 1.000000m);

        var resources = await client.GetFromJsonAsync<List<CatalogResourceDto>>("/api/catalog/resources?scope=global");
        resources.Should().BeEmpty();
    }

    [Fact]
    public async Task JsonImport_SupportsDryRunPreviewAndAppliesChangesTransactionally()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var adminToken = await LoginTokenAsync(client, "admin@archiplan.local", "Admin1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        // Seed MAT-0001 explicitly in this test since global presets are structural without preloaded prices
        var seedMat1Res = await client.PostAsJsonAsync(
            "/api/catalog/resources",
            new CreateResourceRequest("global", "MAT-0001", "Material", "Cemento Portland normal x 50 kg", "bolsa", "ARS", 11800.0000m, new DateOnly(2026, 12, 1)));
        seedMat1Res.StatusCode.Should().Be(HttpStatusCode.Created);

        var importDocument = new CatalogExportDocument(
            SchemaVersion: "1.0",
            ExportedAtUtc: DateTimeOffset.UtcNow,
            Scope: "global",
            Resources:
            [
                new CatalogExportResourceEntry(
                    "MAT-0001",
                    "Material",
                    "Cemento Portland normal x 50 kg",
                    "bolsa",
                    "ARS",
                    14999.5000m,
                    new DateOnly(2026, 12, 12)),
                new CatalogExportResourceEntry(
                    "MAT-0900",
                    "Material",
                    "Impermeabilizante cementicio bicomponente",
                    "kg",
                    "ARS",
                    4850.0000m,
                    new DateOnly(2026, 12, 12))
            ],
            Templates: []);

        // Dry run must preview without mutating DB
        var dryRunResponse = await client.PostAsJsonAsync(
            "/api/catalog/import/json",
            new CatalogImportJsonRequest(DryRun: true, Scope: "global", Document: importDocument));
        dryRunResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var dryRunResult = await dryRunResponse.Content.ReadFromJsonAsync<CatalogImportResult>();
        dryRunResult!.Applied.Should().BeFalse();
        dryRunResult.CreatedCount.Should().Be(1);
        dryRunResult.UpdatedCount.Should().Be(1);

        var beforeApply = await client.GetFromJsonAsync<List<CatalogResourceDto>>("/api/catalog/resources?search=MAT-0900");
        beforeApply.Should().BeEmpty();

        // Apply import
        var applyResponse = await client.PostAsJsonAsync(
            "/api/catalog/import/json",
            new CatalogImportJsonRequest(DryRun: false, Scope: "global", Document: importDocument));
        applyResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var applyResult = await applyResponse.Content.ReadFromJsonAsync<CatalogImportResult>();
        applyResult!.Applied.Should().BeTrue();

        var updatedMat1 = await client.GetFromJsonAsync<List<CatalogResourceDto>>("/api/catalog/resources?search=MAT-0001");
        updatedMat1!.Single(r => r.Code == "MAT-0001").UnitPrice.Should().Be(14999.5000m);

        var createdMat900 = await client.GetFromJsonAsync<List<CatalogResourceDto>>("/api/catalog/resources?search=MAT-0900");
        createdMat900.Should().ContainSingle(r => r.Code == "MAT-0900" && r.UnitPrice == 4850.0000m);
    }

    [Fact]
    public async Task SqlExportAndBatchImport_RejectsUnsafeSqlAndRollsBackOnError()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var adminToken = await LoginTokenAsync(client, "admin@archiplan.local", "Admin1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var seedMat1Res = await client.PostAsJsonAsync(
            "/api/catalog/resources",
            new CreateResourceRequest("global", "MAT-0001", "Material", "Cemento Portland normal x 50 kg", "bolsa", "ARS", 11800.0000m, new DateOnly(2026, 12, 1)));
        seedMat1Res.StatusCode.Should().Be(HttpStatusCode.Created);

        var exportSqlResponse = await client.GetAsync(new Uri("/api/catalog/export/sql?scope=global", UriKind.Relative));
        exportSqlResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var exportedSql = await exportSqlResponse.Content.ReadAsStringAsync();
        exportedSql.Should().Contain("INSERT INTO catalog_resources");
        exportedSql.Should().Contain("ON CONFLICT (code) DO UPDATE");

        // Unsafe SQL must be rejected with 400
        var maliciousResponse = await client.PostAsJsonAsync(
            "/api/catalog/import/sql-batch",
            new CatalogImportSqlBatchRequest(DryRun: false, Scope: "global", SqlScript: "DROP TABLE catalog_resources;"));
        maliciousResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Partial failing batch must roll back atomically (first UPDATE valid, second references non-existent code)
        var failingBatch = """
            UPDATE catalog_resources SET unit_price = 99999.0000, effective_date = '2026-12-12' WHERE code = 'MAT-0001';
            UPDATE catalog_resources SET unit_price = 5000.0000, effective_date = '2026-12-12' WHERE code = 'MAT-9999';
            """;
        var rollbackResponse = await client.PostAsJsonAsync(
            "/api/catalog/import/sql-batch",
            new CatalogImportSqlBatchRequest(DryRun: false, Scope: "global", SqlScript: failingBatch));
        rollbackResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var mat1AfterRollback = await client.GetFromJsonAsync<List<CatalogResourceDto>>("/api/catalog/resources?search=MAT-0001");
        mat1AfterRollback!.Single(r => r.Code == "MAT-0001").UnitPrice.Should().NotBe(99999.0000m);

        // Safe valid SQL batch updates price cleanly
        var validBatch = "UPDATE catalog_resources SET unit_price = 15200.7500, effective_date = '2026-12-12' WHERE code = 'MAT-0001';";
        var validResponse = await client.PostAsJsonAsync(
            "/api/catalog/import/sql-batch",
            new CatalogImportSqlBatchRequest(DryRun: false, Scope: "global", SqlScript: validBatch));
        validResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var mat1AfterApply = await client.GetFromJsonAsync<List<CatalogResourceDto>>("/api/catalog/resources?search=MAT-0001");
        mat1AfterApply!.Single(r => r.Code == "MAT-0001").UnitPrice.Should().Be(15200.7500m);
    }

    [Fact]
    public async Task Professional_CannotMutateGlobalCatalog_ButCanCreateTenantPrivateResource()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var profToken = await LoginTokenAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", profToken);

        var forbiddenGlobal = await client.PostAsJsonAsync(
            "/api/catalog/resources",
            new CreateResourceRequest("global", null, "Material", "Intento Global", "u", "ARS", 1000m, new DateOnly(2026, 12, 12)));
        forbiddenGlobal.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var allowedTenant = await client.PostAsJsonAsync(
            "/api/catalog/resources",
            new CreateResourceRequest("tenant", null, "Material", "Piedra Natural Privada", "m2", "USD", 42.5000m, new DateOnly(2026, 12, 12)));
        allowedTenant.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await allowedTenant.Content.ReadFromJsonAsync<CatalogResourceDto>();
        created!.Scope.Should().Be("tenant");
        created.Code.Should().Be("MAT-0001");
    }
}

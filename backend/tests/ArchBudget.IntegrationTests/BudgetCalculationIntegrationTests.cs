using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Catalog;
using ArchBudget.Application.Projects;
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

public sealed class BudgetCalculationIntegrationTests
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
    public async Task BudgetCrud_RecalculatesAndPersistsExactHierarchyTotalsTransactionally()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var token = await LoginTokenAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Create empty project (no presets) to build exact budget from scratch via CRUD
        var projectResp = await client.PostAsJsonAsync("/api/projects", new CreateProjectRequest(
            "Edificio Oficinas Centro", "Rosario", 500m, 40m, "Desarrolladora Sur",
            null, null, null, 300, 30, "Certificación mensual", "", "", "ARS", "USD", []));
        projectResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var project = await projectResp.Content.ReadFromJsonAsync<ProjectDetailDto>();
        var versionId = project!.SelectedVersion.Id;

        // 1. Create Chapter R01
        var chResp = await client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/chapters",
            new CreateProjectChapterRequest(null, "Estructura", "Estructura principal", 1));
        chResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var tree = await chResp.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
        var chapterId = tree!.Chapters.Single().Id;
        tree.Chapters[0].Code.Should().Be("R01");

        // 2. Create SubChapter R01.01
        var subResp = await client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/chapters/{chapterId}/subchapters",
            new CreateProjectSubChapterRequest(null, "Hormigón Armado", null, 1));
        subResp.StatusCode.Should().Be(HttpStatusCode.Created);
        tree = await subResp.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
        var subId = tree!.Chapters[0].SubChapters.Single().Id;
        tree.Chapters[0].SubChapters[0].Code.Should().Be("R01.01");

        // 3. Create Item R01.01.001 with takeoff quantity = 25.5000 m3
        var itemResp = await client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/subchapters/{subId}/items",
            new CreateProjectItemRequest(null, "Losas macizas H-21", "m3", 25.5000m, "Hormigón bombeado", 1));
        itemResp.StatusCode.Should().Be(HttpStatusCode.Created);
        tree = await itemResp.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
        var itemId = tree!.Chapters[0].SubChapters[0].Items.Single().Id;

        // 4. Create tenant Catalog resource (MAT-0001) + add it along with manual Labor resource (MO-0001)
        var createMatRes = await client.PostAsJsonAsync(
            "/api/catalog/resources",
            new CreateResourceRequest("tenant", "MAT-0001", "Material", "Cemento Portland normal x 50 kg", "bolsa", "ARS", 10000.0000m, new DateOnly(2026, 12, 1)));
        createMatRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var mat1 = (await createMatRes.Content.ReadFromJsonAsync<CatalogResourceDto>())!;

        var addMatResp = await client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/items/{itemId}/resources",
            new CreateProjectItemResourceRequest(
                CatalogResourceId: mat1.Id,
                ResourceCode: null,
                ResourceType: null,
                ResourceName: null,
                Unit: null,
                CurrencyCode: "ARS",
                UnitPrice: 10000.0000m,
                ConsumptionPerUnit: 7.000000m,
                TheoreticalWastePercent: 5.0000m));
        addMatResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var addLaborResp = await client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/items/{itemId}/resources",
            new CreateProjectItemResourceRequest(
                CatalogResourceId: null,
                ResourceCode: "MO-0001",
                ResourceType: "Labor",
                ResourceName: "Cuadrilla Hormigón",
                Unit: "hh",
                CurrencyCode: "ARS",
                UnitPrice: 6000.0000m,
                ConsumptionPerUnit: 4.500000m,
                TheoreticalWastePercent: 0.0000m));
        addLaborResp.StatusCode.Should().Be(HttpStatusCode.Created);

        // MAT: 7 * 1.05 * 10000 = 73,500.0000
        // MO:  4.5 * 1.00 * 6000 = 27,000.0000
        // ItemDirectUnitCost = 100,500.0000
        // ItemDirectTotal = 25.5 * 100,500 = 2,562,750.0000
        var calculatedTree = await client.GetFromJsonAsync<CalculatedBudgetTreeDto>(
            $"/api/projects/{project.Id}/versions/{versionId}/tree");
        calculatedTree!.ProjectDirectTotal.Should().Be(2_562_750.0000m);
        calculatedTree.MaterialsDirectTotal.Should().Be(1_874_250.0000m);
        calculatedTree.LaborDirectTotal.Should().Be(688_500.0000m);
        var calcItem = calculatedTree.Chapters[0].SubChapters[0].Items[0];
        calcItem.MaterialsUnitCost.Should().Be(73_500.0000m);
        calcItem.LaborUnitCost.Should().Be(27_000.0000m);
        calcItem.ItemDirectUnitCost.Should().Be(100_500.0000m);
        calcItem.ItemDirectTotal.Should().Be(2_562_750.0000m);
        calcItem.IncidencePercent.Should().Be(100.0000m);

        // Verify persisted columns directly in database!
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArchBudgetDbContext>();
            var persistedVersion = await db.BudgetVersions
                .IgnoreQueryFilters()
                .Include(v => v.Chapters)
                .ThenInclude(c => c.SubChapters)
                .ThenInclude(s => s.Items)
                .ThenInclude(i => i.Resources)
                .SingleAsync(v => v.Id == versionId);

            persistedVersion.DirectTotal.Should().Be(2_562_750.0000m);
            persistedVersion.Chapters.Single().DirectTotal.Should().Be(2_562_750.0000m);
            persistedVersion.Chapters.Single().SubChapters.Single().DirectTotal.Should().Be(2_562_750.0000m);
            var persistedItem = persistedVersion.Chapters.Single().SubChapters.Single().Items.Single();
            persistedItem.DirectUnitCost.Should().Be(100_500.0000m);
            persistedItem.DirectTotal.Should().Be(2_562_750.0000m);
            persistedItem.Resources.Single(r => r.ResourceCode == "MAT-0001").EffectiveQuantity.Should().Be(7.350000m);
            persistedItem.Resources.Single(r => r.ResourceCode == "MAT-0001").LineDirectCost.Should().Be(73_500.0000m);
        }

        // Delete labor line -> recalculates automatically
        var laborLineId = calcItem.Lines.Single(l => l.ResourceCode == "MO-0001").Id;
        var delLaborResp = await client.DeleteAsync(
            new Uri($"/api/projects/{project.Id}/versions/{versionId}/items/{itemId}/resources/{laborLineId}", UriKind.Relative));
        delLaborResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var afterDeleteTree = await delLaborResp.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
        afterDeleteTree!.ProjectDirectTotal.Should().Be(1_874_250.0000m);

        // Delete chapter -> recalculates to 0.0000
        var delChapterResp = await client.DeleteAsync(
            new Uri($"/api/projects/{project.Id}/versions/{versionId}/chapters/{chapterId}", UriKind.Relative));
        delChapterResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var emptyTree = await delChapterResp.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
        emptyTree!.ProjectDirectTotal.Should().Be(0.0000m);
        emptyTree.Chapters.Should().BeEmpty();
    }
}

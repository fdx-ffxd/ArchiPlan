using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Catalog;
using ArchBudget.Application.Projects;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Infrastructure.Persistence;
using ArchBudget.Infrastructure.Persistence.Seeding;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace ArchBudget.IntegrationTests;

public sealed class CatalogStructuralSeedingIntegrationTests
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
    public async Task Seeder_LoadsAllFiveJsonStructuralDatasetsWithExactCountsAndZeroPreloadedPrices()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var token = await LoginTokenAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var templates = await client.GetFromJsonAsync<List<CatalogTemplateSummaryDto>>("/api/catalog/templates?scope=global");
        templates.Should().NotBeNull();
        templates!.Should().HaveCount(5);

        var expectedCounts = new Dictionary<string, (int Chapters, int SubChapters, int Items)>(StringComparer.Ordinal)
        {
            ["HUMEDA"] = (21, 40, 170),
            ["METAL"] = (14, 20, 69),
            ["MADERA"] = (14, 14, 60),
            ["PAISAJISMO"] = (11, 15, 53),
            ["INTERIORISMO"] = (12, 14, 56)
        };

        var totalChapters = 0;
        var totalSubChapters = 0;
        var totalItems = 0;

        foreach (var (code, expected) in expectedCounts)
        {
            var summary = templates!.Single(t => t.Code == code);
            summary.ChapterCount.Should().Be(expected.Chapters, $"typology {code} chapter count");
            summary.ItemCount.Should().Be(expected.Items, $"typology {code} item count");

            var tree = await client.GetFromJsonAsync<CatalogTemplateTreeDto>($"/api/catalog/templates/{summary.Id}/tree");
            tree.Should().NotBeNull();
            tree!.Chapters.Should().HaveCount(expected.Chapters);

            var subChapters = tree.Chapters.SelectMany(c => c.SubChapters).ToList();
            subChapters.Should().HaveCount(expected.SubChapters, $"typology {code} subchapter count");

            var items = subChapters.SelectMany(s => s.Items).ToList();
            items.Should().HaveCount(expected.Items, $"typology {code} item count");

            items.Should().OnlyContain(item =>
                UnitOfMeasure.IsValid(item.Unit)
                && LaborTradeCatalog.IsValid(item.LaborTrade)
                && item.StandardLaborHoursPerUnit > 0m
                && item.LaborConditioningFactor >= 1.000000m
                && item.EffectiveLaborHoursPerUnit > 0m
                && item.Resources.Count == 0);

            totalChapters += tree.Chapters.Count;
            totalSubChapters += subChapters.Count;
            totalItems += items.Count;
        }

        totalChapters.Should().Be(72);
        totalSubChapters.Should().Be(103);
        totalItems.Should().Be(408);

        // Zero preloaded global resources/prices
        var globalResources = await client.GetFromJsonAsync<List<CatalogResourceDto>>("/api/catalog/resources?scope=global");
        globalResources.Should().BeEmpty();
    }

    [Fact]
    public async Task Seeder_IsIdempotent_PreservesManuallyLoadedPricesAndNeverTouchesTenantOrProjectData()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var adminClient = factory.CreateClient();
        using var profClient = factory.CreateClient();

        var adminToken = await LoginTokenAsync(adminClient, "admin@archiplan.local", "Admin1234!");
        var profToken = await LoginTokenAsync(profClient, "arquitecto@archiplan.local", "Arqui1234!");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        profClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", profToken);

        var templates = await adminClient.GetFromJsonAsync<List<CatalogTemplateSummaryDto>>("/api/catalog/templates?scope=global");
        var humeda = templates!.Single(t => t.Code == "HUMEDA");
        var metal = templates!.Single(t => t.Code == "METAL");

        // 1) Admin manually adds a global resource and attaches it to HUMEDA R01.01.001
        var createGlobalRes = await adminClient.PostAsJsonAsync(
            "/api/catalog/resources",
            new CreateResourceRequest("global", "MAT-0001", "Material", "Bolsa residuo reforzada", "u", "ARS", 1250.5000m, new DateOnly(2026, 10, 15)));
        createGlobalRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var manualResource = (await createGlobalRes.Content.ReadFromJsonAsync<CatalogResourceDto>())!;

        var humedaTreeBefore = await adminClient.GetFromJsonAsync<CatalogTemplateTreeDto>($"/api/catalog/templates/{humeda.Id}/tree");
        var humedaFirstItem = humedaTreeBefore!.Chapters[0].SubChapters[0].Items[0];
        var upsertApuRes = await adminClient.PostAsJsonAsync(
            $"/api/catalog/items/{humedaFirstItem.Id}/resources",
            new UpsertItemResourceRequest(manualResource.Id, 2.000000m, 5.0000m));
        upsertApuRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2) Professional creates a tenant-private resource & a project cloned from METAL (0 prices)
        var tenantResResp = await profClient.PostAsJsonAsync(
            "/api/catalog/resources",
            new CreateResourceRequest("tenant", "MAT-0010", "Material", "Perfil privado tenant", "kg", "USD", 2.5000m, new DateOnly(2026, 10, 15)));
        tenantResResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var projectRes = await profClient.PostAsJsonAsync(
            "/api/projects",
            new CreateProjectRequest(
                "Nave Metálica Sin Precios", "Rosario", 400m, 0m, "Industria Sur", null, null, null,
                180, 30, "Certificación mensual", "", "", "ARS", "USD", [metal.Id]));
        projectRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var project = (await projectRes.Content.ReadFromJsonAsync<ProjectDetailDto>())!;

        // 3) Run CatalogPresetSeeder a SECOND time directly on PostgreSQL 19
        using (var scope = factory.Services.CreateScope())
        {
            var seeder = scope.ServiceProvider.GetRequiredService<CatalogPresetSeeder>();
            await seeder.SeedAsync(CancellationToken.None);

            var db = scope.ServiceProvider.GetRequiredService<ArchBudgetDbContext>();
            var globalChapters = await db.CatalogChapters.IgnoreQueryFilters().CountAsync(c => c.TenantId == null);
            var globalSubs = await db.CatalogSubChapters.IgnoreQueryFilters().CountAsync(s => s.TenantId == null);
            var globalItems = await db.CatalogItems.IgnoreQueryFilters().CountAsync(i => i.TenantId == null);
            var globalChapterDeps = await db.CatalogChapterDependencies.IgnoreQueryFilters().CountAsync(d => d.TenantId == null);
            var globalItemDeps = await db.CatalogItemDependencies.IgnoreQueryFilters().CountAsync(d => d.TenantId == null);

            globalChapters.Should().Be(72);
            globalSubs.Should().Be(103);
            globalItems.Should().Be(408);
            globalChapterDeps.Should().Be(129);
            globalItemDeps.Should().Be(83);
        }

        // Verify manually added global APU + price survived re-seeding
        var humedaTreeAfter = await adminClient.GetFromJsonAsync<CatalogTemplateTreeDto>($"/api/catalog/templates/{humeda.Id}/tree");
        var humedaFirstItemAfter = humedaTreeAfter!.Chapters[0].SubChapters[0].Items.Single(i => i.Id == humedaFirstItem.Id);
        humedaFirstItemAfter.Resources.Should().ContainSingle(r =>
            r.CatalogResourceId == manualResource.Id
            && r.UnitPrice == 1250.5000m
            && r.Yield == 2.000000m
            && r.WastePercentage == 5.0000m);

        // Verify tenant resource and project remained completely intact
        var tenantResourcesAfter = await profClient.GetFromJsonAsync<List<CatalogResourceDto>>("/api/catalog/resources?scope=tenant");
        tenantResourcesAfter.Should().ContainSingle(r => r.Code == "MAT-0010" && r.UnitPrice == 2.5000m);

        var projectAfter = await profClient.GetFromJsonAsync<ProjectDetailDto>($"/api/projects/{project.Id}");
        projectAfter!.SelectedVersion.Chapters.Should().HaveCount(14);
        projectAfter.SelectedVersion.DirectTotal.Should().Be(0.0000m);
    }

    [Fact]
    public async Task ProjectCloningAndQuickImport_OnPriceFreeStructuralItems_CalculatesZeroCleanlyAndRecalculatesAfterManualApuLoad()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var profClient = factory.CreateClient();

        var profToken = await LoginTokenAsync(profClient, "arquitecto@archiplan.local", "Arqui1234!");
        profClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", profToken);

        var templates = await profClient.GetFromJsonAsync<List<CatalogTemplateSummaryDto>>("/api/catalog/templates?scope=global");
        var madera = templates!.Single(t => t.Code == "MADERA");
        var paisajismo = templates!.Single(t => t.Code == "PAISAJISMO");

        // 1) Create project cloned from MADERA preset (zero prices) and verify freeze hash + zero incidences
        var clonedRes = await profClient.PostAsJsonAsync(
            "/api/projects",
            new CreateProjectRequest(
                "Cabaña Madera Estructural", "Bariloche", 110m, 25m, "Familia Sur", null, null, null,
                150, 30, "Anticipo 30%", "", "", "ARS", "USD", [madera.Id]));
        clonedRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var clonedProject = (await clonedRes.Content.ReadFromJsonAsync<ProjectDetailDto>())!;

        var zeroTree = await profClient.GetFromJsonAsync<CalculatedBudgetTreeDto>(
            $"/api/projects/{clonedProject.Id}/versions/{clonedProject.SelectedVersion.Id}/tree");
        zeroTree!.ProjectDirectTotal.Should().Be(0.0000m);
        zeroTree.TotalPrimaryCurrency.Should().Be(0.0000m);
        zeroTree.TotalSecondaryCurrency.Should().Be(0.0000m);
        zeroTree.Chapters.Should().HaveCount(14);
        zeroTree.Chapters.Should().OnlyContain(c => c.IncidencePercent == 0.0000m);

        var freezeZeroRes = await profClient.PostAsync(
            new Uri($"/api/projects/{clonedProject.Id}/versions/{clonedProject.SelectedVersion.Id}/freeze", UriKind.Relative),
            null);
        freezeZeroRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var frozenZero = (await freezeZeroRes.Content.ReadFromJsonAsync<BudgetVersionDetailDto>())!;
        frozenZero.FrozenHashSha256.Should().NotBeNullOrWhiteSpace();
        frozenZero.FrozenHashSha256!.Length.Should().Be(64);

        // 2) Create empty project, quick-import 2 structural items from PAISAJISMO with initial quantities, then add APU manually
        var emptyProjRes = await profClient.PostAsJsonAsync(
            "/api/projects",
            new CreateProjectRequest(
                "Parque Exterior Selectivo", "Funes", 0m, 0m, "Club Náutico", null, null, null,
                90, 15, "Contra avance", "", "", "ARS", "USD", []));
        emptyProjRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var emptyProj = (await emptyProjRes.Content.ReadFromJsonAsync<ProjectDetailDto>())!;
        var vId = emptyProj.SelectedVersion.Id;

        var paisajismoTree = await profClient.GetFromJsonAsync<CatalogTemplateTreeDto>($"/api/catalog/templates/{paisajismo.Id}/tree");
        var pItem1 = paisajismoTree!.Chapters[0].SubChapters[0].Items[0];
        var pItem2 = paisajismoTree.Chapters[1].SubChapters[0].Items[0];

        var quickImportRes = await profClient.PostAsJsonAsync(
            $"/api/projects/{emptyProj.Id}/versions/{vId}/import-from-catalog",
            new ImportFromCatalogRequest(
                TemplateCode: "PAISAJISMO",
                Items:
                [
                    new ImportCatalogItemSelection(pItem1.Id, 250.0000m),
                    new ImportCatalogItemSelection(pItem2.Id, 40.0000m)
                ]));
        quickImportRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var quickImport = (await quickImportRes.Content.ReadFromJsonAsync<ImportFromCatalogResultDto>())!;
        quickImport.ImportedItemsCount.Should().Be(2);
        quickImport.ImportedResourcesCount.Should().Be(0);
        quickImport.TotalDirectPrimary.Should().Be(0.0000m);
        quickImport.GrandTotalPrimary.Should().Be(0.0000m);

        var importedItem1 = quickImport.Tree.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .Single(i => i.SourceCatalogItemId == pItem1.Id);

        // Manually add Material + Labor APU lines and confirm exact deterministic recalculation
        // MAT: 1.000000 * 1.10 * 4000 = 4400.0000
        // MO:  0.500000 * 1.00 * 7200 = 3600.0000
        // UnitCost = 8000.0000 | Total (250 * 8000) = 2,000,000.0000
        (await profClient.PostAsJsonAsync(
            $"/api/projects/{emptyProj.Id}/versions/{vId}/items/{importedItem1.Id}/resources",
            new CreateProjectItemResourceRequest(null, "MAT-0001", "Material", "Sustrato seleccionado", "m3", "ARS", 4_000.0000m, 1.000000m, 10.0000m)))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var afterLaborRes = await profClient.PostAsJsonAsync(
            $"/api/projects/{emptyProj.Id}/versions/{vId}/items/{importedItem1.Id}/resources",
            new CreateProjectItemResourceRequest(null, "MO-0001", "Labor", "Oficial paisajista", "hs", "ARS", 7_200.0000m, 0.500000m, 0.0000m));
        afterLaborRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var recalculatedTree = (await afterLaborRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!;
        recalculatedTree.ProjectDirectTotal.Should().Be(2_000_000.0000m);
        recalculatedTree.MaterialsDirectTotal.Should().Be(1_100_000.0000m);
        recalculatedTree.LaborDirectTotal.Should().Be(900_000.0000m);

        var recalculatedItem1 = recalculatedTree.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .Single(i => i.Id == importedItem1.Id);
        recalculatedItem1.ItemDirectUnitCost.Should().Be(8_000.0000m);
        recalculatedItem1.ItemDirectTotal.Should().Be(2_000_000.0000m);
        recalculatedItem1.IncidencePercent.Should().Be(100.0000m);
    }

    [Fact]
    public void CatalogStructureJsonLoader_RejectsEmbeddedPricesAndInvalidConstraints()
    {
        const string jsonWithPrice = """
            {
              "schemaVersion": "3.0-catalog-scheduling",
              "includesPrices": false,
              "template": { "code": "HUMEDA", "name": "Test", "description": "Desc" },
              "chapters": [
                {
                  "code": "R01",
                  "name": "Rubro",
                  "sortOrder": 1,
                  "subChapters": [
                    {
                      "code": "R01.01",
                      "name": "Sub",
                      "sortOrder": 1,
                      "items": [
                        {
                          "code": "R01.01.001",
                          "name": "Item",
                          "unitOfMeasure": "m2",
                          "laborTrade": "ALBANILERIA",
                          "crewComposition": "1 Oficial",
                          "standardLaborHoursPerUnit": 1.0,
                          "laborConditioningFactor": 1.0,
                          "laborConditioningNotes": "",
                          "requiredEquipmentNotes": "",
                          "unitPrice": 5000
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """;

        Action actPrice = () => CatalogStructureJsonLoader.ParseAndValidate(jsonWithPrice, "test.json");
        actPrice.Should().Throw<InvalidOperationException>()
            .WithMessage("*unitPrice*");

        const string jsonLowFactor = """
            {
              "schemaVersion": "3.0-catalog-scheduling",
              "includesPrices": false,
              "template": { "code": "HUMEDA", "name": "Test", "description": "Desc" },
              "chapters": [
                {
                  "code": "R01",
                  "name": "Rubro",
                  "sortOrder": 1,
                  "subChapters": [
                    {
                      "code": "R01.01",
                      "name": "Sub",
                      "sortOrder": 1,
                      "items": [
                        {
                          "code": "R01.01.001",
                          "name": "Item",
                          "unitOfMeasure": "m2",
                          "laborTrade": "ALBANILERIA",
                          "crewComposition": "1 Oficial",
                          "standardLaborHoursPerUnit": 1.0,
                          "laborConditioningFactor": 0.9,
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

        Action actFactor = () => CatalogStructureJsonLoader.ParseAndValidate(jsonLowFactor, "test-factor.json");
        actFactor.Should().Throw<InvalidOperationException>()
            .WithMessage("*laborConditioningFactor*");
    }
}

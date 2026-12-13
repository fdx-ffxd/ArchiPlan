using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Catalog;
using ArchBudget.Application.Financials;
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

public sealed class CatalogQuickImportAndLaborConditioningIntegrationTests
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
    public async Task ImportFromCatalog_ClonesChaptersAndLooseItemsWithInitialQuantities_ReusesHierarchy_IsolatesCatalog_AndBlocksFrozenVersion()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;

        using var adminClient = factory.CreateClient();
        var adminToken = await LoginTokenAsync(adminClient, "admin@archiplan.local", "Admin1234!");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        // Fetch HUMEDA template tree and add a structural item (0 APU lines) with full labor conditioning
        var templates = await adminClient.GetFromJsonAsync<List<CatalogTemplateSummaryDto>>("/api/catalog/templates");
        var humeda = templates!.Single(t => t.Code == "HUMEDA");
        var humedaTree = await adminClient.GetFromJsonAsync<CatalogTemplateTreeDto>($"/api/catalog/templates/{humeda.Id}/tree");
        var firstChapter = humedaTree!.Chapters[0];
        var firstSubChapter = firstChapter.SubChapters[0];
        var secondChapter = humedaTree.Chapters[1];

        var structuralCreateRes = await adminClient.PostAsJsonAsync(
            "/api/catalog/items",
            new CreateCatalogItemRequest(
                firstSubChapter.Id,
                Code: null,
                Name: "Cartel de obra reglamentario (estructural)",
                Unit: "u",
                TechnicalDescription: "Ítem estructural sin precios precargados",
                SortOrder: 2,
                SourceReferenceCode: "1.02",
                LaborTrade: "CARPINTERIA_MADERA",
                CrewComposition: "1 Oficial Carpintero + 1 Ayudante",
                StandardLaborHoursPerUnit: 3.500000m,
                LaborConditioningFactor: 1.200000m,
                LaborConditioningNotes: "Instalación en frente sobre vía pública",
                RequiredEquipmentNotes: "Escalera dieléctrica y taladro"));
        structuralCreateRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var structuralCatalogItem = await structuralCreateRes.Content.ReadFromJsonAsync<CatalogItemDto>();
        structuralCatalogItem!.EffectiveLaborHoursPerUnit.Should().Be(4.200000m);
        structuralCatalogItem.Resources.Should().BeEmpty();

        // Update existing catalog item #1 with labor conditioning too
        var existingCatalogItem = firstSubChapter.Items[0];
        var updateCatRes = await adminClient.PutAsJsonAsync(
            $"/api/catalog/items/{existingCatalogItem.Id}",
            new UpdateCatalogItemRequest(
                existingCatalogItem.Name,
                existingCatalogItem.Unit,
                existingCatalogItem.TechnicalDescription,
                existingCatalogItem.SortOrder,
                SourceReferenceCode: "1.01",
                LaborTrade: "MOVIMIENTO_SUELOS",
                CrewComposition: "1 Oficial + 2 Ayudantes",
                StandardLaborHoursPerUnit: 0.400000m,
                LaborConditioningFactor: 1.250000m,
                LaborConditioningNotes: "Terreno con desnivel pronunciado",
                RequiredEquipmentNotes: "Nivel óptico"));
        updateCatRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Attach an explicit MO-0001 resource to existingCatalogItem so import2 tests APU cloning & MO sync
        var createMoRes = await adminClient.PostAsJsonAsync(
            "/api/catalog/resources",
            new CreateResourceRequest("global", "MO-0001", "Labor", "Oficial especializado", "hs", "ARS", 6800.0000m, new DateOnly(2026, 10, 1)));
        createMoRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var globalMo = (await createMoRes.Content.ReadFromJsonAsync<CatalogResourceDto>())!;
        var attachMoRes = await adminClient.PostAsJsonAsync(
            $"/api/catalog/items/{existingCatalogItem.Id}/resources",
            new UpsertItemResourceRequest(globalMo.Id, 0.250000m, 0.0000m));
        attachMoRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Login as Professional and create an empty project (0 presets)
        using var profClient = factory.CreateClient();
        var profToken = await LoginTokenAsync(profClient, "arquitecto@archiplan.local", "Arqui1234!");
        profClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", profToken);

        var createProjectRes = await profClient.PostAsJsonAsync(
            "/api/projects",
            new CreateProjectRequest(
                "Vivienda Importación Selectiva",
                "Rosario",
                160m,
                20m,
                "Comitente Selectivo",
                "20-30405060-7",
                "Bv. Oroño 900",
                "cliente@test.local",
                180,
                30,
                "Anticipo 30%",
                "No incluye trámites",
                "Obra nueva",
                "ARS",
                "USD",
                []));
        createProjectRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var project = await createProjectRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
        var versionId = project!.SelectedVersion.Id;

        // Add an indirect cost line (10% of direct) to confirm full transactional recalculation
        var addIndirectRes = await profClient.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/indirect-costs",
            new CreateIndirectCostItemRequest(null, "GASTOS_GENERALES", "Gastos generales de obra", "PERCENTAGE_OF_DIRECT", 10.0000m, 1));
        addIndirectRes.StatusCode.Should().Be(HttpStatusCode.Created);

        // 1) Import full Chapter 2 + loose structural item from Chapter 1 with InitialQuantity = 2
        var import1Res = await profClient.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/import-from-catalog",
            new ImportFromCatalogRequest(
                TemplateCode: "HUMEDA",
                ChapterIds: [secondChapter.Id],
                SubChapterIds: null,
                Items: [new ImportCatalogItemSelection(structuralCatalogItem.Id, 2.0000m)]));
        import1Res.StatusCode.Should().Be(HttpStatusCode.OK);
        var import1 = await import1Res.Content.ReadFromJsonAsync<ImportFromCatalogResultDto>();
        import1!.ImportedChaptersCount.Should().Be(2);
        import1.ImportedSubChaptersCount.Should().Be(secondChapter.SubChapters.Count + 1);
        import1.ImportedItemsCount.Should().Be(secondChapter.SubChapters.Sum(s => s.Items.Count) + 1);
        import1.ReusedChaptersCount.Should().Be(0);

        var importedStructural = import1.Tree.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .Single(i => i.SourceCatalogItemId == structuralCatalogItem.Id);
        importedStructural.TakeoffQuantity.Should().Be(2.0000m);
        importedStructural.SourceReferenceCode.Should().Be("1.02");
        importedStructural.LaborTrade.Should().Be("CARPINTERIA_MADERA");
        importedStructural.StandardLaborHoursPerUnit.Should().Be(3.500000m);
        importedStructural.LaborConditioningFactor.Should().Be(1.200000m);
        importedStructural.EffectiveLaborHoursPerUnit.Should().Be(4.200000m);
        importedStructural.ItemDirectUnitCost.Should().Be(0.0000m);
        importedStructural.Lines.Should().BeEmpty();

        // 2) Import another loose item from Chapter 1 with InitialQuantity = 100 -> must REUSE Chapter 1 and SubChapter 1!
        var import2Res = await profClient.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/import-from-catalog",
            new ImportFromCatalogRequest(
                TemplateCode: null,
                ChapterIds: null,
                SubChapterIds: null,
                Items: [new ImportCatalogItemSelection(existingCatalogItem.Id, 100.0000m)]));
        import2Res.StatusCode.Should().Be(HttpStatusCode.OK);
        var import2 = await import2Res.Content.ReadFromJsonAsync<ImportFromCatalogResultDto>();
        import2!.ImportedChaptersCount.Should().Be(0);
        import2.ImportedSubChaptersCount.Should().Be(0);
        import2.ReusedChaptersCount.Should().Be(1);
        import2.ReusedSubChaptersCount.Should().Be(1);
        import2.ImportedItemsCount.Should().Be(1);
        import2.TotalDirectPrimary.Should().BeGreaterThan(0m);
        import2.TotalIndirectPrimary.Should().BeGreaterThan(0m);
        import2.GrandTotalPrimary.Should().Be(import2.TotalDirectPrimary + import2.TotalIndirectPrimary);

        // Verify chapter 1 now holds both items without duplicating the chapter or subchapter
        var ch1InProject = import2.Tree.Chapters.Single(c => c.Name == firstChapter.Name);
        ch1InProject.SubChapters.Should().ContainSingle();
        ch1InProject.SubChapters[0].Items.Should().HaveCount(2);
        ch1InProject.SubChapters[0].Items.Select(i => i.Code).Should().OnlyHaveUniqueItems();

        // 3) Edit imported project item -> verify source CatalogItem is completely isolated!
        var editProjItemRes = await profClient.PutAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/items/{importedStructural.Id}",
            new UpdateBudgetItemRequest(
                importedStructural.Code,
                "Cartel modificado SOLO en proyecto",
                "u",
                5.0000m,
                "Cambio privado del proyecto",
                SourceReferenceCode: "PRY-99",
                LaborTrade: "OBRA_SECA",
                CrewComposition: "1 Oficial Durlero",
                StandardLaborHoursPerUnit: 5.000000m,
                LaborConditioningFactor: 1.500000m,
                LaborConditioningNotes: "Nota privada",
                RequiredEquipmentNotes: "Equipo privado"));
        editProjItemRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var catalogTreeAfter = await adminClient.GetFromJsonAsync<CatalogTemplateTreeDto>($"/api/catalog/templates/{humeda.Id}/tree");
        var catalogItemAfter = catalogTreeAfter!.Chapters[0].SubChapters[0].Items
            .Single(i => i.Id == structuralCatalogItem.Id);
        catalogItemAfter.Name.Should().Be("Cartel de obra reglamentario (estructural)");
        catalogItemAfter.LaborTrade.Should().Be("CARPINTERIA_MADERA");
        catalogItemAfter.StandardLaborHoursPerUnit.Should().Be(3.500000m);

        // 4) Sync MO hours on imported item #2 (specify MO-0001 explicitly since it has 2 MO lines)
        var importedItemWithApu = ch1InProject.SubChapters[0].Items
            .Single(i => i.SourceCatalogItemId == existingCatalogItem.Id);
        var moLine = importedItemWithApu.Lines.First(l => l.ResourceType == "Labor");
        var syncMoRes = await profClient.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/items/{importedItemWithApu.Id}/sync-labor-hours",
            new SyncItemLaborHoursRequest(moLine.Id));
        syncMoRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var syncedTree = await syncMoRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
        var syncedItem = syncedTree!.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .Single(i => i.Id == importedItemWithApu.Id);
        // 0.400000 * 1.250000 = 0.500000
        syncedItem.Lines.Single(l => l.Id == moLine.Id).ConsumptionPerUnit.Should().Be(0.500000m);

        // 5) Freeze version -> import-from-catalog and sync-labor-hours must both return 409 Conflict!
        var freezeRes = await profClient.PostAsync(
            new Uri($"/api/projects/{project.Id}/versions/{versionId}/freeze", UriKind.Relative),
            null);
        freezeRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var blockedImportRes = await profClient.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/import-from-catalog",
            new ImportFromCatalogRequest(TemplateCode: "HUMEDA"));
        blockedImportRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var blockedSyncRes = await profClient.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{versionId}/items/{importedItemWithApu.Id}/sync-labor-hours",
            new SyncItemLaborHoursRequest(moLine.Id));
        blockedSyncRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 6) Verify AuditLog recorded BUDGET_IMPORTED_FROM_CATALOG
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArchBudgetDbContext>();
        var auditLogs = await db.AuditLogs
            .IgnoreQueryFilters()
            .Where(a => a.Action == "BUDGET_IMPORTED_FROM_CATALOG" && a.EntityId == versionId.ToString())
            .ToListAsync();
        auditLogs.Should().HaveCount(2);
    }

    [Fact]
    public async Task CatalogSqlAndJsonExportImport_PreservesLaborConditioningFieldsOnPostgres()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var adminClient = factory.CreateClient();

        var adminToken = await LoginTokenAsync(adminClient, "admin@archiplan.local", "Admin1234!");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        // Export SQL and confirm catalog_items conditioning statements are present
        var sqlExportRes = await adminClient.GetAsync(new Uri("/api/catalog/export/sql?scope=global", UriKind.Relative));
        sqlExportRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var exportedSql = await sqlExportRes.Content.ReadAsStringAsync();
        exportedSql.Should().Contain("UPDATE catalog_items SET source_reference_code =");
        exportedSql.Should().Contain("labor_conditioning_factor =");

        // Apply SQL batch updating labor conditioning of HUMEDA R01.01.001
        const string itemSqlBatch = """
            UPDATE catalog_items SET source_reference_code = '1.01', labor_trade = 'MOVIMIENTO_SUELOS', crew_composition = '1 Oficial + 1 Ayudante', standard_labor_hours_per_unit = 0.750000, labor_conditioning_factor = 1.300000, labor_conditioning_notes = 'Terreno irregular', required_equipment_notes = 'Nivel láser' FROM catalog_subchapters sc JOIN catalog_chapters ch ON ch.id = sc.chapter_id JOIN catalog_templates t ON t.id = ch.template_id WHERE catalog_items.subchapter_id = sc.id AND t.code = 'HUMEDA' AND catalog_items.code = 'R01.01.001';
            """;

        var batchRes = await adminClient.PostAsJsonAsync(
            "/api/catalog/import/sql-batch",
            new CatalogImportSqlBatchRequest(DryRun: false, Scope: "global", SqlScript: itemSqlBatch));
        batchRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var batchResult = await batchRes.Content.ReadFromJsonAsync<CatalogImportResult>();
        batchResult!.Applied.Should().BeTrue();
        batchResult.UpdatedCount.Should().Be(1);

        // Verify via JSON export that all labor conditioning values persisted with exact precision
        var jsonExportRes = await adminClient.GetFromJsonAsync<CatalogExportDocument>("/api/catalog/export/json?scope=global");
        var exportedItem = jsonExportRes!.Templates
            .Single(t => t.Code == "HUMEDA")
            .Chapters.Single(c => c.Code == "R01")
            .SubChapters.Single(s => s.Code == "R01.01")
            .Items.Single(i => i.Code == "R01.01.001");

        exportedItem.SourceReferenceCode.Should().Be("1.01");
        exportedItem.LaborTrade.Should().Be("MOVIMIENTO_SUELOS");
        exportedItem.CrewComposition.Should().Be("1 Oficial + 1 Ayudante");
        exportedItem.StandardLaborHoursPerUnit.Should().Be(0.750000m);
        exportedItem.LaborConditioningFactor.Should().Be(1.300000m);
        exportedItem.LaborConditioningNotes.Should().Be("Terreno irregular");
        exportedItem.RequiredEquipmentNotes.Should().Be("Nivel láser");
    }
}

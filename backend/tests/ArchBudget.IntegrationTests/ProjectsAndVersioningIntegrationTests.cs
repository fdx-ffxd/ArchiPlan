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

public sealed class ProjectsAndVersioningIntegrationTests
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
    public async Task DeepCloneFromMultiplePresets_DoesNotMutateMasterCatalog()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var profToken = await LoginTokenAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", profToken);

        var templates = await client.GetFromJsonAsync<List<CatalogTemplateSummaryDto>>("/api/catalog/templates");
        var humeda = templates!.Single(t => t.Code == "HUMEDA");
        var paisajismo = templates!.Single(t => t.Code == "PAISAJISMO");

        var createResponse = await client.PostAsJsonAsync("/api/projects", new CreateProjectRequest(
            Name: "Vivienda Unifamiliar Los Robles",
            Location: "Nordelta, Buenos Aires",
            CoveredAreaM2: 245.5000m,
            SemiCoveredAreaM2: 48.2500m,
            ClientName: "Familia Martínez",
            ClientTaxId: "20-28123456-7",
            ClientAddress: "Av. Libertador 1200",
            ClientContact: "martinez@cliente.com",
            ExecutionTermDays: 360,
            OfferValidityDays: 30,
            PaymentTerms: "Anticipo 30% y certificaciones mensuales.",
            Exclusions: "No incluye mobiliario suelto.",
            TechnicalNotes: "Según planos municipales aprobados.",
            BaseCurrencyCode: "ARS",
            SecondaryCurrencyCode: "USD",
            PresetTemplateIds: [humeda.Id, paisajismo.Id]));

        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var project = await createResponse.Content.ReadFromJsonAsync<ProjectDetailDto>();
        project!.Code.Should().StartWith("PRY-");
        project.SelectedVersion.VersionCode.Should().Be("v1");
        project.SelectedVersion.Status.Should().Be("BORRADOR");
        // 21 chapters from HUMEDA + 11 re-sequenced chapters from PAISAJISMO = 32 unique chapters
        project.SelectedVersion.Chapters.Should().HaveCount(32);
        project.SelectedVersion.Chapters.Select(c => c.Code).Should().OnlyHaveUniqueItems();
        project.SelectedVersion.DirectTotal.Should().Be(0.0000m);

        var firstItem = project.SelectedVersion.Chapters[0].SubChapters[0].Items[0];
        firstItem.Resources.Should().BeEmpty();
        var originalCatalogTree = await client.GetFromJsonAsync<CatalogTemplateTreeDto>(
            $"/api/catalog/templates/{humeda.Id}/tree");
        var originalCatalogItemName = originalCatalogTree!.Chapters[0].SubChapters[0].Items[0].Name;

        // Edit project item and add a local APU resource
        var editItemResponse = await client.PutAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{project.SelectedVersion.Id}/items/{firstItem.Id}",
            new UpdateBudgetItemRequest(null, "Ítem Modificado en Proyecto", firstItem.Unit, 120.0000m, "Ajuste local"));
        editItemResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var addResResponse = await client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/versions/{project.SelectedVersion.Id}/items/{firstItem.Id}/resources",
            new CreateProjectItemResourceRequest(
                null,
                "MAT-0001",
                "Material",
                "Insumo Local Editado",
                "u",
                "ARS",
                99999.0000m,
                1.000000m,
                0.0000m));
        addResResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        // Verify Master Catalog was NEVER modified
        var catalogTreeAfter = await client.GetFromJsonAsync<CatalogTemplateTreeDto>(
            $"/api/catalog/templates/{humeda.Id}/tree");
        catalogTreeAfter!.Chapters[0].SubChapters[0].Items[0].Name.Should().Be(originalCatalogItemName);
        catalogTreeAfter.Chapters[0].SubChapters[0].Items[0].Resources.Should().BeEmpty();
    }

    [Fact]
    public async Task FrozenVersion_BlocksMutationsWith409_IgnoresCatalogPriceUpdates_AndAllowsV2AndAdditional()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var profClient = factory.CreateClient();
        using var adminClient = factory.CreateClient();

        var profToken = await LoginTokenAsync(profClient, "arquitecto@archiplan.local", "Arqui1234!");
        var adminToken = await LoginTokenAsync(adminClient, "admin@archiplan.local", "Admin1234!");
        profClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", profToken);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var templates = await profClient.GetFromJsonAsync<List<CatalogTemplateSummaryDto>>("/api/catalog/templates");
        var humeda = templates!.Single(t => t.Code == "HUMEDA");
        var interiorismo = templates!.Single(t => t.Code == "INTERIORISMO");

        // Admin explicitly loads a global MAT-0001 resource and links it to a HUMEDA item for price-sync testing
        var createGlobalMatRes = await adminClient.PostAsJsonAsync(
            "/api/catalog/resources",
            new CreateResourceRequest("global", "MAT-0001", "Material", "Cemento Portland normal x 50 kg", "bolsa", "ARS", 11800.0000m, new DateOnly(2026, 12, 1)));
        createGlobalMatRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var globalMat1 = (await createGlobalMatRes.Content.ReadFromJsonAsync<CatalogResourceDto>())!;

        var humedaCatalogTree = await adminClient.GetFromJsonAsync<CatalogTemplateTreeDto>($"/api/catalog/templates/{humeda.Id}/tree");
        var firstCatalogItem = humedaCatalogTree!.Chapters[0].SubChapters[0].Items[0];
        var linkApuRes = await adminClient.PostAsJsonAsync(
            $"/api/catalog/items/{firstCatalogItem.Id}/resources",
            new UpsertItemResourceRequest(globalMat1.Id, 0.250000m, 5.0000m));
        linkApuRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var createdProject = await (await profClient.PostAsJsonAsync("/api/projects", new CreateProjectRequest(
            "Casa Patio Sur", "Córdoba", 180m, 30m, "Estudio Comitente", null, null, null,
            240, 15, "Contra certificado", "Sin exclusiones", "", "ARS", "USD", [humeda.Id])))
            .Content.ReadFromJsonAsync<ProjectDetailDto>();

        var v1 = createdProject!.SelectedVersion;
        var masonryItem = v1.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .First(i => i.Resources.Any(r => r.ResourceCode == "MAT-0001"));
        var mat1Line = masonryItem.Resources.Single(r => r.ResourceCode == "MAT-0001");
        var originalMat1Price = mat1Line.UnitPrice;

        // Admin updates MAT-0001 price in Master Catalog
        var updateCatalogRes = await adminClient.PutAsJsonAsync(
            $"/api/catalog/resources/{globalMat1.Id}",
            new UpdateResourceRequest(globalMat1.Name, globalMat1.Unit, "ARS", 16500.0000m, new DateOnly(2026, 12, 12)));
        updateCatalogRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Dry-run sync on Draft v1 previews the change without modifying v1
        var drySync = await (await profClient.PostAsJsonAsync(
            $"/api/projects/{createdProject.Id}/versions/{v1.Id}/sync-catalog-prices",
            new SyncCatalogPricesRequest(DryRun: true))).Content.ReadFromJsonAsync<CatalogPriceSyncResult>();
        drySync!.Applied.Should().BeFalse();
        drySync.UpdatedCount.Should().BeGreaterThan(0);
        drySync.Changes.Should().Contain(c => c.ResourceCode == "MAT-0001" && c.OldUnitPrice == originalMat1Price && c.NewUnitPrice == 16500.0000m);

        // Apply sync on Draft v1
        var applySync = await (await profClient.PostAsJsonAsync(
            $"/api/projects/{createdProject.Id}/versions/{v1.Id}/sync-catalog-prices",
            new SyncCatalogPricesRequest(DryRun: false))).Content.ReadFromJsonAsync<CatalogPriceSyncResult>();
        applySync!.Applied.Should().BeTrue();

        // Freeze v1
        var freezeResp = await profClient.PostAsync(
            new Uri($"/api/projects/{createdProject.Id}/versions/{v1.Id}/freeze", UriKind.Relative),
            content: null);
        freezeResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var frozenV1 = await freezeResp.Content.ReadFromJsonAsync<BudgetVersionDetailDto>();
        frozenV1!.Status.Should().Be("CONGELADO");
        frozenV1.FrozenHashSha256.Should().NotBeNullOrWhiteSpace();
        frozenV1.FrozenHashSha256!.Length.Should().Be(64);

        // Admin changes MAT-0001 price again -> Frozen v1 MUST stay untouched and reject sync/edit with 409 Conflict
        await adminClient.PutAsJsonAsync(
            $"/api/catalog/resources/{globalMat1.Id}",
            new UpdateResourceRequest(globalMat1.Name, globalMat1.Unit, "ARS", 21000.0000m, new DateOnly(2026, 12, 12)));

        var blockedItemEdit = await profClient.PutAsJsonAsync(
            $"/api/projects/{createdProject.Id}/versions/{v1.Id}/items/{masonryItem.Id}",
            new UpdateBudgetItemRequest(null, "Intento Congelado", masonryItem.Unit, 50m, ""));
        var blockedResourceEdit = await profClient.PutAsJsonAsync(
            $"/api/projects/{createdProject.Id}/versions/{v1.Id}/items/{masonryItem.Id}/resources/{mat1Line.Id}",
            new UpdateBudgetItemResourceRequest(mat1Line.ResourceName, mat1Line.Unit, "ARS", 1m, mat1Line.Yield, mat1Line.WastePercentage));
        var blockedSync = await profClient.PostAsJsonAsync(
            $"/api/projects/{createdProject.Id}/versions/{v1.Id}/sync-catalog-prices",
            new SyncCatalogPricesRequest(DryRun: false));
        var blockedClone = await profClient.PostAsJsonAsync(
            $"/api/projects/{createdProject.Id}/versions/{v1.Id}/clone-presets",
            new ClonePresetsRequest([interiorismo.Id]));

        blockedItemEdit.StatusCode.Should().Be(HttpStatusCode.Conflict);
        blockedResourceEdit.StatusCode.Should().Be(HttpStatusCode.Conflict);
        blockedSync.StatusCode.Should().Be(HttpStatusCode.Conflict);
        blockedClone.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Verify v1 still holds 16500.0000m (NOT 21000.0000m)
        var frozenDetail = await profClient.GetFromJsonAsync<ProjectDetailDto>(
            $"/api/projects/{createdProject.Id}?versionId={v1.Id}");
        frozenDetail!.SelectedVersion.Chapters
            .SelectMany(c => c.SubChapters).SelectMany(s => s.Items).SelectMany(i => i.Resources)
            .Where(r => r.ResourceCode == "MAT-0001")
            .Should().OnlyContain(r => r.UnitPrice == 16500.0000m);

        // Create v2 (cloning from frozen v1) -> editable Draft
        var v2Resp = await profClient.PostAsJsonAsync(
            $"/api/projects/{createdProject.Id}/versions/next",
            new CreateNextVersionRequest(v1.Id));
        v2Resp.StatusCode.Should().Be(HttpStatusCode.Created);
        var v2 = await v2Resp.Content.ReadFromJsonAsync<BudgetVersionDetailDto>();
        v2!.VersionCode.Should().Be("v2");
        v2.Type.Should().Be("BASE");
        v2.Status.Should().Be("BORRADOR");
        v2.Chapters.Should().HaveCount(frozenV1.Chapters.Count);

        // Create ADICIONAL linked to v1
        var addResp = await profClient.PostAsJsonAsync(
            $"/api/projects/{createdProject.Id}/versions/additional",
            new CreateAdditionalVersionRequest(v1.Id, [interiorismo.Id]));
        addResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var additional = await addResp.Content.ReadFromJsonAsync<BudgetVersionDetailDto>();
        additional!.VersionCode.Should().Be("ADIC-01");
        additional.Type.Should().Be("ADICIONAL");
        additional.BaseVersionId.Should().Be(v1.Id);
        additional.Chapters.Should().NotBeEmpty();
    }

    [Fact]
    public async Task StudioProfile_UpdatesCommercialDefaultsAndValidatesLogoUpload()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var profToken = await LoginTokenAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", profToken);

        var updateResp = await client.PutAsJsonAsync("/api/studio/profile", new UpdateStudioProfileRequest(
            StudioName: "Estudio Arq. Rodríguez & Asoc.",
            ProfessionalLicense: "CPAU N° 28412",
            Address: "Av. Santa Fe 2100, CABA",
            Phone: "+54 11 5555-1234",
            Email: "estudio@rodriguez-arq.com",
            DefaultPaymentTerms: "40% anticipo, 60% certificados quincenales.",
            DefaultExclusions: "No incluye trámites ante distribuidoras.",
            DefaultFooterText: "Documento técnico confidencial."));
        updateResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Reject invalid MIME type
        using var badForm = new MultipartFormDataContent();
        using var badContent = new ByteArrayContent("not-an-image"u8.ToArray());
        badContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        badForm.Add(badContent, "file", "bad.txt");
        var badUpload = await client.PostAsync(new Uri("/api/studio/profile/logo", UriKind.Relative), badForm);
        badUpload.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Accept valid PNG signature
        byte[] validPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
        using var goodForm = new MultipartFormDataContent();
        using var pngContent = new ByteArrayContent(validPng);
        pngContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        goodForm.Add(pngContent, "file", "logo-estudio.png");
        var goodUpload = await client.PostAsync(new Uri("/api/studio/profile/logo", UriKind.Relative), goodForm);
        goodUpload.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedProfile = await goodUpload.Content.ReadFromJsonAsync<StudioProfileDto>();
        updatedProfile!.HasLogo.Should().BeTrue();
        updatedProfile.LogoContentType.Should().Be("image/png");

        var downloadLogo = await client.GetAsync(new Uri("/api/studio/profile/logo", UriKind.Relative));
        downloadLogo.StatusCode.Should().Be(HttpStatusCode.OK);
        downloadLogo.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
    }
}

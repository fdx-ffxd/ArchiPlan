using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Procurement;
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

public sealed class ProcurementAndExplosionIntegrationTests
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

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<AuthTokenResponse>();
        return payload!.AccessToken;
    }

    [Fact]
    public async Task SuppliersMultipleQuotesAndApplyToDraft_ShouldRecalculateApusAndBlockFrozenVersions()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();
            var token = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // 1. Create project with 2 items sharing MAT-0001
            var prjRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Obra Explosión y Compras", "Tigre", 200m, 30m, "Comitente Compras",
                    null, null, null, 240, 30, null, null, null, "ARS", "USD", []));
            prjRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var project = await prjRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var versionId = project.SelectedVersion.Id;

            var ch = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters",
                new CreateProjectChapterRequest("R01", "Albañilería", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single();

            var sub = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters/{ch.Id}/subchapters",
                new CreateProjectSubChapterRequest("R01.01", "Muros y Contrapisos", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters.Single();

            var item1 = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{sub.Id}/items",
                new CreateProjectItemRequest("R01.01.001", "Muro 18", "m2", 10m, "Desc", 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters[0].Items.Single();

            var item2 = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{sub.Id}/items",
                new CreateProjectItemRequest("R01.01.002", "Contrapiso", "m2", 20m, "Desc", 2)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters[0].Items.Single(i => i.Code == "R01.01.002");

            // MAT-0001 in both items: item1 (10 * 1.0 * 1.10 = 11 bol), item2 (20 * 0.5 * 1.00 = 10 bol) -> Gross 21 bol @ 10,000 = 210,000 ARS
            await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item1.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0001", "Material", "Cemento Portland", "bol", "ARS", 10_000.0000m, 1.000000m, 10.0000m));
            await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item2.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0001", "Material", "Cemento Portland", "bol", "ARS", 10_000.0000m, 0.500000m, 0.0000m));
            await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item1.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MO-0001", "Labor", "Oficial", "hh", "ARS", 5_000.0000m, 2.000000m, 0.0000m));

            // 2. Verify resource explosion quadrature and traceability
            var explosion = await client.GetFromJsonAsync<ResourceExplosionDto>(
                $"/api/projects/{projectId}/versions/{versionId}/resource-explosion");
            explosion.Should().NotBeNull();
            explosion!.ProjectDirectTotalBase.Should().Be(310_000.0000m); // 210,000 + 100,000
            explosion.ExplodedTotalBase.Should().Be(310_000.0000m);

            var cement = explosion.Resources.Single(r => r.ResourceCode == "MAT-0001");
            cement.NetQuantity.Should().Be(20.000000m);
            cement.WasteQuantity.Should().Be(1.000000m);
            cement.GrossQuantity.Should().Be(21.000000m);
            cement.Participations.Should().HaveCount(2);

            // 3. Create 2 suppliers and competing quotes for MAT-0001
            var supARes = await client.PostAsJsonAsync(
                "/api/suppliers",
                new CreateSupplierRequest("Corralón Norte SA", "30-71111111-9", "Materiales Gruesos", "Juan", "ventas@norte.test", "11-4000-0001", null));
            supARes.StatusCode.Should().Be(HttpStatusCode.Created);
            var supA = await supARes.Content.ReadFromJsonAsync<SupplierDto>();

            var supBRes = await client.PostAsJsonAsync(
                "/api/suppliers",
                new CreateSupplierRequest("Distribuidora Sur SRL", "30-72222222-8", "Cementos y Áridos", "Ana", "cotiz@sur.test", "11-4000-0002", null));
            supBRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var supB = await supBRes.Content.ReadFromJsonAsync<SupplierDto>();

            var quoteARes = await client.PostAsJsonAsync(
                $"/api/suppliers/{supA!.Id}/quotes",
                new CreateSupplierQuoteRequest("MAT-0001", "Cemento Portland", "bol", "ARS", 9_500.0000m, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 31), "Contado", null));
            quoteARes.StatusCode.Should().Be(HttpStatusCode.Created);

            var quoteBRes = await client.PostAsJsonAsync(
                $"/api/suppliers/{supB!.Id}/quotes",
                new CreateSupplierQuoteRequest("MAT-0001", "Cemento Portland", "bol", "ARS", 8_800.0000m, new DateOnly(2026, 12, 11), new DateOnly(2026, 12, 31), "30 días", "Mejor precio volumen"));
            quoteBRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var quoteB = await quoteBRes.Content.ReadFromJsonAsync<SupplierQuoteDto>();

            // Verify comparison picks Distribuidora Sur SRL (8,800) as BestQuoteId
            var comparisons = await client.GetFromJsonAsync<List<ResourceQuoteComparisonDto>>(
                "/api/suppliers/comparisons?resourceCode=MAT-0001");
            comparisons.Should().ContainSingle();
            comparisons![0].BestQuoteId.Should().Be(quoteB!.Id);
            comparisons[0].BestUnitPrice.Should().Be(8_800.0000m);

            // 4. Apply winning quote B to BORRADOR version -> both APUs update (21 * 8,800 + 100,000 = 284,800 ARS)
            var applyRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/apply-supplier-quote",
                new ApplySupplierQuoteRequest(quoteB.Id));
            applyRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var applied = await applyRes.Content.ReadFromJsonAsync<ApplySupplierQuoteResultDto>();
            applied!.UpdatedApuLinesCount.Should().Be(2);
            applied.PreviousDirectTotal.Should().Be(310_000.0000m);
            applied.NewDirectTotal.Should().Be(284_800.0000m);

            // 5. Freeze version and confirm HTTP 409 Conflict blocks applying quotes
            var freezeRes = await client.PostAsync($"/api/projects/{projectId}/versions/{versionId}/freeze", null);
            freezeRes.StatusCode.Should().Be(HttpStatusCode.OK);

            var blockedApplyRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/apply-supplier-quote",
                new ApplySupplierQuoteRequest(quoteB.Id));
            blockedApplyRes.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }
        finally
        {
            await factory.DisposeAsync();
            if (sqlite is not null)
            {
                await sqlite.DisposeAsync();
            }
        }
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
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

public sealed class FinancialsAndClientShieldIntegrationTests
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
    public async Task ClientViewEndpoint_ShouldStrictlyShieldIndividualIndirectsAndApuBreakdown_AndRespectFreezeLock()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();
            var token = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // 1. Create project and direct work item (Direct Total = 1,000,000 ARS)
            var createProjectRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Residencia Blindaje Cliente",
                    "Vicente López",
                    240m,
                    40m,
                    "Comitente Privado",
                    null, null, null, 300, 30, null, null, null, "ARS", "USD", []));
            createProjectRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var project = await createProjectRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var versionId = project.SelectedVersion.Id;

            var chRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters",
                new CreateProjectChapterRequest("R01", "Obra Gruesa", null, 1));
            var tree = await chRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var chId = tree!.Chapters.Single().Id;

            var subRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters/{chId}/subchapters",
                new CreateProjectSubChapterRequest("R01.01", "Mampostería", null, 1));
            tree = await subRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var subId = tree!.Chapters[0].SubChapters.Single().Id;

            var itemRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{subId}/items",
                new CreateProjectItemRequest("R01.01.001", "Muro portante 18 cm", "m2", 100.0000m, "Muro ejecutado", 1));
            tree = await itemRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var itemId = tree!.Chapters[0].SubChapters[0].Items.Single().Id;

            // Add internal APU resources (100 m2 * (6,000 + 4,000) = 1,000,000 ARS)
            await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{itemId}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0001", "Material", "Ladrillo Proveedor Secreto", "u", "ARS", 6000.0000m, 1.000000m, 0.0000m));
            await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{itemId}/resources",
                new CreateProjectItemResourceRequest(null, "MO-0001", "Labor", "Cuadrilla Oficial Interna", "hh", "ARS", 4000.0000m, 1.000000m, 0.0000m));

            // 2. Add confidential indirect cost items
            var ind1Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/indirect-costs",
                new CreateIndirectCostItemRequest(
                    "IND-01", "BENEFICIO", "Margen Beneficio Privado Estudio", "PERCENTAGE_OF_DIRECT", 17.3500m, 1));
            ind1Res.StatusCode.Should().Be(HttpStatusCode.Created);

            var ind2Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/indirect-costs",
                new CreateIndirectCostItemRequest(
                    "IND-02", "IMPREVISTOS", "Colchón Imprevistos Secreto", "PERCENTAGE_OF_SUBTOTAL", 6.4500m, 2));
            ind2Res.StatusCode.Should().Be(HttpStatusCode.Created);

            var ind3Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/indirect-costs",
                new CreateIndirectCostItemRequest(
                    "IND-03", "GASTOS_GENERALES", "Estructura Central Oficina", "FIXED_AMOUNT", 50_000.0000m, 3));
            ind3Res.StatusCode.Should().Be(HttpStatusCode.Created);

            // 3. Configure Professional Fees, Pension & College Contributions
            var feeRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/professional-fees",
                new UpdateProfessionalFeeConfigRequest(
                    "PERCENTAGE",
                    "DIRECT_PLUS_INDIRECT",
                    10.0000m,
                    "PERCENTAGE_OF_FEES",
                    18.0000m,
                    "FIXED_GLOBAL",
                    25_000.0000m,
                    "Costos Indirectos, Gastos Generales y Gestión de Obra",
                    ShowFeesAndContributionsInClientView: true));
            feeRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var proSummary = await feeRes.Content.ReadFromJsonAsync<ProfessionalBudgetSummaryDto>();

            // IND-01: 17.35% of 1,000,000 = 173,500.0000 (running: 1,173,500)
            // IND-02: 6.45% of 1,173,500 = 75,690.7500 (running: 1,249,190.75)
            // IND-03: Fixed 50,000.0000 (running: 1,299,190.75)
            // Total Indirects = 299,190.7500
            proSummary!.IndirectCostItems.Should().HaveCount(3);
            proSummary.IndirectTotalPrimary.Should().Be(299_190.7500m);
            proSummary.WorkSubtotalPrimary.Should().Be(1_299_190.7500m);
            proSummary.ProfessionalFeesPrimary.Should().Be(129_919.08m);
            proSummary.PensionContributionPrimary.Should().Be(23_385.43m);
            proSummary.CollegeContributionPrimary.Should().Be(25_000.00m);
            proSummary.GrandTotalPrimary.Should().Be(1_477_495.26m);

            // 4. SECURITY CONTRACT SHIELD ASSERTIONS ON RAW JSON OF /client-view
            var clientResponse = await client.GetAsync($"/api/projects/{projectId}/versions/{versionId}/client-view");
            clientResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var rawClientJson = await clientResponse.Content.ReadAsStringAsync();

            // Must NOT leak ANY individual indirect cost description, code, category, percentage, or individual amount
            rawClientJson.Should().NotContain("Margen Beneficio Privado Estudio");
            rawClientJson.Should().NotContain("Colchón Imprevistos Secreto");
            rawClientJson.Should().NotContain("Estructura Central Oficina");
            rawClientJson.Should().NotContain("IND-01");
            rawClientJson.Should().NotContain("IND-02");
            rawClientJson.Should().NotContain("IND-03");
            rawClientJson.Should().NotContain("BENEFICIO");
            rawClientJson.Should().NotContain("IMPREVISTOS");
            rawClientJson.Should().NotContain("GASTOS_GENERALES");
            rawClientJson.Should().NotContain("17.35");
            rawClientJson.Should().NotContain("6.45");
            rawClientJson.Should().NotContain("173500");
            rawClientJson.Should().NotContain("75690.75");
            rawClientJson.Should().NotContain("indirectCostItems");

            // Must NOT leak ANY APU internal components or unit cost splits
            rawClientJson.Should().NotContain("Ladrillo Proveedor Secreto");
            rawClientJson.Should().NotContain("Cuadrilla Oficial Interna");
            rawClientJson.Should().NotContain("MAT-0001");
            rawClientJson.Should().NotContain("MO-0001");
            rawClientJson.Should().NotContain("materialsUnitCost");
            rawClientJson.Should().NotContain("laborUnitCost");
            rawClientJson.Should().NotContain("theoreticalWastePercent");

            // MUST contain ONLY consolidated global indirect item + work items + configured fees/contributions
            var clientDto = await clientResponse.Content.ReadFromJsonAsync<ClientBudgetSummaryDto>();
            clientDto.Should().NotBeNull();
            clientDto!.DirectWorkTotalPrimary.Should().Be(1_000_000.0000m);
            clientDto.GlobalIndirectCostItem.Code.Should().Be("IND-GLOBAL");
            clientDto.GlobalIndirectCostItem.Label.Should().Be("Costos Indirectos, Gastos Generales y Gestión de Obra");
            clientDto.GlobalIndirectCostItem.AmountPrimary.Should().Be(299_190.7500m);
            clientDto.FeesAndContributions.Should().NotBeNull();
            clientDto.FeesAndContributions!.ProfessionalFeesPrimary.Should().Be(129_919.08m);
            clientDto.ClientGrandTotalPrimary.Should().Be(1_477_495.26m);

            // 5. Freeze version and confirm HTTP 409 Conflict blocks indirect/fee mutations
            var freezeRes = await client.PostAsync($"/api/projects/{projectId}/versions/{versionId}/freeze", null);
            freezeRes.StatusCode.Should().Be(HttpStatusCode.OK);

            var blockedIndRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/indirect-costs",
                new CreateIndirectCostItemRequest(null, "OTROS", "Bloqueado", "FIXED_AMOUNT", 1000m, 4));
            blockedIndRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

            var blockedFeeRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/professional-fees",
                new UpdateProfessionalFeeConfigRequest("FIXED_GLOBAL", "DIRECT_COST", 100m, "FIXED_GLOBAL", 0m, "FIXED_GLOBAL", 0m, null, true));
            blockedFeeRes.StatusCode.Should().Be(HttpStatusCode.Conflict);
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

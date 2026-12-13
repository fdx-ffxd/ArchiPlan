using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Economics;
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

public sealed class EconomicsAndIndexationIntegrationTests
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
    public async Task GlobalExchangeRateChange_ShouldNotAlterFrozenVersion_AndIndexationRecalculatesDraftApus()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var adminClient = factory.CreateClient();
            using var proClient = factory.CreateClient();

            var adminToken = await LoginAsync(adminClient, "admin@archiplan.local", "Admin1234!");
            var proToken = await LoginAsync(proClient, "arquitecto@archiplan.local", "Arqui1234!");
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            proClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", proToken);

            // 1. Verify seeded exchange rates & IPC/ICC series exist
            var rates = await proClient.GetFromJsonAsync<List<ExchangeRateDto>>("/api/economics/exchange-rates");
            rates.Should().NotBeNull();
            rates!.Count.Should().BeGreaterThanOrEqualTo(5);

            var mepRate = rates.First(r => r.RateType == "MEP" && r.EffectiveDate == new DateOnly(2026, 12, 1));
            mepRate.Rate.Should().Be(1200.000000m);

            var iccIndices = await proClient.GetFromJsonAsync<List<PriceIndexRecordDto>>("/api/economics/indices?indexType=ICC");
            iccIndices.Should().NotBeNull();
            iccIndices!.Count.Should().BeGreaterThanOrEqualTo(6);

            // 2. Create project with mixed ARS + USD APU
            var createProjectRes = await proClient.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Vivienda Bimonetaria",
                    "San Isidro",
                    180m,
                    20m,
                    "Comitente FX",
                    null,
                    null,
                    null,
                    240,
                    30,
                    null,
                    null,
                    null,
                    "ARS",
                    "USD",
                    []));
            createProjectRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var project = await createProjectRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var v1Id = project.SelectedVersion.Id;

            // Assign MEP 1200 rate explicitly to v1
            var assignRes = await proClient.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/exchange-rate",
                new AssignVersionExchangeRateRequest(mepRate.Id));
            assignRes.StatusCode.Should().Be(HttpStatusCode.OK);

            // Create R01 -> R01.01 -> R01.01.001 (qty 10)
            var chRes = await proClient.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/chapters",
                new CreateProjectChapterRequest("R01", "Terminaciones", null, 1));
            var tree = await chRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var chapterId = tree!.Chapters.Single().Id;

            var subRes = await proClient.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/chapters/{chapterId}/subchapters",
                new CreateProjectSubChapterRequest("R01.01", "Pisos", null, 1));
            tree = await subRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var subId = tree!.Chapters[0].SubChapters.Single().Id;

            var itemRes = await proClient.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/subchapters/{subId}/items",
                new CreateProjectItemRequest("R01.01.001", "Porcelanato", "m2", 10.0000m, "Desc", 1));
            tree = await itemRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var itemId = tree!.Chapters[0].SubChapters[0].Items.Single().Id;

            // Add 1 USD resource (USD 50 * 1 = ARS 60,000 / m2) and 1 ARS labor resource (ARS 24,000 / m2)
            var addUsdRes = await proClient.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/items/{itemId}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0001", "Material", "Porcelanato USD", "m2", "USD", 50.0000m, 1.000000m, 0.0000m));
            addUsdRes.StatusCode.Should().Be(HttpStatusCode.Created);

            var addArsRes = await proClient.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/items/{itemId}/resources",
                new CreateProjectItemResourceRequest(null, "MO-0001", "Labor", "Colocación ARS", "m2", "ARS", 24_000.0000m, 1.000000m, 0.0000m));
            addArsRes.StatusCode.Should().Be(HttpStatusCode.Created);

            // Check dual-currency calculated tree (displayCurrency=USD)
            var usdTree = await proClient.GetFromJsonAsync<CalculatedBudgetTreeDto>(
                $"/api/projects/{projectId}/versions/{v1Id}/tree?displayCurrency=USD");
            usdTree.Should().NotBeNull();
            usdTree!.DisplayCurrencyCode.Should().Be("USD");
            usdTree.AppliedExchangeRateValue.Should().Be(1200.000000m);
            usdTree.AppliedExchangeRateDate.Should().Be(new DateOnly(2026, 12, 1));
            usdTree.TotalPrimaryCurrency.Should().Be(840_000.0000m);   // (60,000 + 24,000) * 10
            usdTree.TotalSecondaryCurrency.Should().Be(700.0000m);      // (50 + 20) * 10

            // 3. Dry-run and Apply ICC Indexation (2026-07: 100 -> 2026-12: 114.693496, factor 1.146935) on ALL_LOCAL
            var baseIcc = iccIndices.Single(i => i.PeriodCode == "2026-07");
            var targetIcc = iccIndices.Single(i => i.PeriodCode == "2026-12");

            var dryRunRes = await proClient.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/indexation",
                new ApplyIndexationRequest("ICC", baseIcc.Id, targetIcc.Id, "ALL_LOCAL", DryRun: true));
            dryRunRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var dryRun = await dryRunRes.Content.ReadFromJsonAsync<IndexationResultDto>();
            dryRun!.Applied.Should().BeFalse();
            dryRun.Factor.Should().Be(1.146935m);
            dryRun.AffectedResourcesCount.Should().Be(1); // Only MO-0001 (ARS), USD line skipped!
            dryRun.SkippedResourcesCount.Should().Be(1);

            var applyRes = await proClient.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/indexation",
                new ApplyIndexationRequest("ICC", baseIcc.Id, targetIcc.Id, "ALL_LOCAL", DryRun: false));
            applyRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var applied = await applyRes.Content.ReadFromJsonAsync<IndexationResultDto>();
            applied!.Applied.Should().BeTrue();
            // 24,000 * 1.146935 = 27,526.4400; (60,000 + 27,526.44) * 10 = 875,264.4000
            applied.NewDirectTotalPrimary.Should().Be(875_264.4000m);

            // 4. Freeze v1, capture its SHA-256 hash, then Admin updates Global MEP rate from 1200 -> 1500
            var freezeRes = await proClient.PostAsync($"/api/projects/{projectId}/versions/{v1Id}/freeze", null);
            freezeRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var frozenProjectBefore = await proClient.GetFromJsonAsync<ProjectDetailDto>(
                $"/api/projects/{projectId}?versionId={v1Id}");
            var hashBeforeGlobalFxUpdate = frozenProjectBefore!.SelectedVersion.FrozenHashSha256;
            hashBeforeGlobalFxUpdate.Should().NotBeNullOrWhiteSpace();

            var updateGlobalRateRes = await adminClient.PutAsJsonAsync(
                $"/api/economics/exchange-rates/{mepRate.Id}",
                new UpdateExchangeRateRequest(1500.000000m, "MEP actualizado globalmente"));
            updateGlobalRateRes.StatusCode.Should().Be(HttpStatusCode.OK);

            // Frozen v1 MUST keep exact 1200.000000 rate, exact 875,264.4000 ARS total, and unchanged SHA-256 hash!
            var frozenTree = await proClient.GetFromJsonAsync<CalculatedBudgetTreeDto>(
                $"/api/projects/{projectId}/versions/{v1Id}/tree");
            frozenTree!.AppliedExchangeRateValue.Should().Be(1200.000000m);
            frozenTree.TotalPrimaryCurrency.Should().Be(875_264.4000m);
            var frozenProjectAfter = await proClient.GetFromJsonAsync<ProjectDetailDto>(
                $"/api/projects/{projectId}?versionId={v1Id}");
            frozenProjectAfter!.SelectedVersion.FrozenHashSha256.Should().Be(hashBeforeGlobalFxUpdate);

            // Attempting to reassign exchange rate or apply indexation on frozen v1 must return 409 Conflict
            var blockedFxRes = await proClient.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/exchange-rate",
                new AssignVersionExchangeRateRequest(mepRate.Id));
            blockedFxRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

            var blockedIdxRes = await proClient.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{v1Id}/indexation",
                new ApplyIndexationRequest("ICC", baseIcc.Id, targetIcc.Id, "ALL_LOCAL", DryRun: false));
            blockedIdxRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

            // 5. Verify JSON and SQL Batch Export / Import + Rejection of malicious SQL
            var exportedJson = await proClient.GetFromJsonAsync<EconomicExportDocument>("/api/economics/export/json");
            exportedJson.Should().NotBeNull();
            exportedJson!.SchemaVersion.Should().Be("1.0");
            exportedJson.ExchangeRates.Should().NotBeEmpty();
            exportedJson.PriceIndices.Should().NotBeEmpty();

            var exportedSql = await proClient.GetStringAsync("/api/economics/export/sql");
            exportedSql.Should().Contain("INSERT INTO exchange_rates");
            exportedSql.Should().Contain("INSERT INTO price_index_records");

            var maliciousSqlRes = await proClient.PostAsJsonAsync(
                "/api/economics/import/sql-batch",
                new EconomicImportSqlRequest("tenant", DryRun: false, "DROP TABLE exchange_rates;"));
            maliciousSqlRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            var validSqlImportRes = await proClient.PostAsJsonAsync(
                "/api/economics/import/sql-batch",
                new EconomicImportSqlRequest(
                    "tenant",
                    DryRun: false,
                    "INSERT INTO exchange_rates (base_currency, quote_currency, effective_date, rate, rate_type, source_note) VALUES ('ARS', 'USD', '2026-12-20', 1240.000000, 'CONVENIO', 'Lote SQL');"));
            validSqlImportRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var sqlImportResult = await validSqlImportRes.Content.ReadFromJsonAsync<EconomicImportResult>();
            sqlImportResult!.Applied.Should().BeTrue();
            sqlImportResult.CreatedCount.Should().Be(1);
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

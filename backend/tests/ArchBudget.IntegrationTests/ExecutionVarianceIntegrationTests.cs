using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Execution;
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

public sealed class ExecutionVarianceIntegrationTests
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
    public async Task ActualExpensesCrud_AndVarianceReport_ShouldTrackRealPaymentsAndWasteOnFrozenBudget()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();
            var token = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // 1. Create project + item + APU resource (100 m2 * 1 bol/m2 * 1.10 = 110 bol @ 10,000 = 1,100,000 ARS)
            var prjRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Obra Control Real", "Pilar", 220m, 20m, "Comitente Real",
                    null, null, null, 200, 30, null, null, null, "ARS", "USD", []));
            var project = await prjRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var versionId = project.SelectedVersion.Id;

            var ch = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters",
                new CreateProjectChapterRequest("R01", "Albañilería", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single();

            var sub = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters/{ch.Id}/subchapters",
                new CreateProjectSubChapterRequest("R01.01", "Muros", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters.Single();

            var item = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{sub.Id}/items",
                new CreateProjectItemRequest("R01.01.001", "Muro portante", "m2", 100m, "Desc", 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters[0].Items.Single();

            var treeWithRes = await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0001", "Material", "Cemento Portland", "bol", "ARS", 10_000m, 1m, 10m)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var resourceId = treeWithRes!.Chapters[0].SubChapters[0].Items[0].Lines.Single().Id;

            // Freeze budget version before execution tracking (real expenses must still be recordable!)
            var freezeRes = await client.PostAsync($"/api/projects/{projectId}/versions/{versionId}/freeze", null);
            freezeRes.StatusCode.Should().Be(HttpStatusCode.OK);

            // 2. Record 2 partial real payments (70 bol @ 700,000 + 50 bol @ 500,000 = 120 bol, 1,200,000 ARS)
            var exp1Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/actual-expenses",
                new CreateActualExpenseRequest(
                    versionId, item.Id, resourceId, new DateOnly(2026, 12, 10),
                    null, "Corralón Pilar", "FC-A-0001", 70m, 700_000m, "ARS", 1200m, "MATERIAL", "Entrega 1"));
            exp1Res.StatusCode.Should().Be(HttpStatusCode.Created);
            var exp1 = await exp1Res.Content.ReadFromJsonAsync<ActualExecutionExpenseDto>();

            var exp2Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/actual-expenses",
                new CreateActualExpenseRequest(
                    versionId, item.Id, resourceId, new DateOnly(2026, 12, 15),
                    null, "Corralón Pilar", "FC-A-0002", 50m, 500_000m, "ARS", 1200m, "MATERIAL", "Entrega 2"));
            exp2Res.StatusCode.Should().Be(HttpStatusCode.Created);

            // 3. Fetch variance report
            var report = await client.GetFromJsonAsync<ProjectVarianceReportDto>(
                $"/api/projects/{projectId}/versions/{versionId}/variance-report");
            report.Should().NotBeNull();
            report!.BudgetedTotalPrimary.Should().Be(1_100_000.0000m);
            report.ActualPaidTotalPrimary.Should().Be(1_200_000.0000m);
            report.EconomicVariancePrimary.Should().Be(100_000.0000m);
            report.VarianceStatus.Should().Be("SOBRECOSTO");
            report.TotalExcessWasteImpactPrimary.Should().Be(100_000.0000m);

            var waste = report.AllResourceWasteVariances.Single();
            waste.TheoreticalNetQuantity.Should().Be(100.0000m);
            waste.TheoreticalWasteQuantity.Should().Be(10.0000m);
            waste.ActualConsumedQuantity.Should().Be(120.0000m);
            waste.ActualWasteQuantity.Should().Be(20.0000m);
            waste.ActualWastePercent.Should().Be(20.0000m);
            waste.ExcessWasteDeviation.Should().Be(10.0000m);

            // 4. Delete first payment and verify variance recalculates cleanly to AHORRO (500,000 vs 1,100,000)
            var delRes = await client.DeleteAsync($"/api/projects/{projectId}/actual-expenses/{exp1!.Id}");
            delRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

            var updatedReport = await client.GetFromJsonAsync<ProjectVarianceReportDto>(
                $"/api/projects/{projectId}/versions/{versionId}/variance-report");
            updatedReport!.ActualPaidTotalPrimary.Should().Be(500_000.0000m);
            updatedReport.VarianceStatus.Should().Be("AHORRO");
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

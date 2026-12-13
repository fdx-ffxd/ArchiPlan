using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Certificates;
using ArchBudget.Application.Economics;
using ArchBudget.Application.Execution;
using ArchBudget.Application.Planning;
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

public sealed class PlanningAndCurveIntegrationTests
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
    public async Task GanttCrudCycleRejectionAndInvestmentCurveWithIndicesAndDualCurrency()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();
            var token = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // 1. Register ICC indices for 2027-01, 2027-02, 2027-03 (unique future period avoiding seed collisions)
            (await client.PostAsJsonAsync(
                "/api/economics/indices",
                new CreatePriceIndexRequest("TENANT", "ICC", 2027, 1, 100.000000m, 0m, "CAC Test")))
                .StatusCode.Should().Be(HttpStatusCode.Created);
            (await client.PostAsJsonAsync(
                "/api/economics/indices",
                new CreatePriceIndexRequest("TENANT", "ICC", 2027, 2, 110.000000m, 10m, "CAC Test")))
                .StatusCode.Should().Be(HttpStatusCode.Created);
            (await client.PostAsJsonAsync(
                "/api/economics/indices",
                new CreatePriceIndexRequest("TENANT", "ICC", 2027, 3, 120.000000m, 9.0909m, "CAC Test")))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            // 2. Create project with 2 chapters (R01 = 200,000 ARS, R02 = 100,000 ARS; total = 300,000 ARS)
            var prjRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Casa Curva S", "San Isidro", 240m, 30m, "Comitente Planificación",
                    "30-71111111-2", null, null, 180, 30, null, null, null, "ARS", "USD", []));
            var project = await prjRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var versionId = project.SelectedVersion.Id;

            var ch1 = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters",
                new CreateProjectChapterRequest("R01", "Estructura", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single(c => c.Code == "R01");
            var sub1 = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters/{ch1.Id}/subchapters",
                new CreateProjectSubChapterRequest("R01.01", "Hormigón", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single(c => c.Id == ch1.Id).SubChapters.Single();
            var item1 = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{sub1.Id}/items",
                new CreateProjectItemRequest("R01.01.001", "Platea", "m2", 100m, "H30", 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single(c => c.Id == ch1.Id).SubChapters[0].Items.Single();
            await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item1.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0001", "Material", "Hormigón H30", "m3", "ARS", 2_000m, 1m, 0m));

            var ch2 = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters",
                new CreateProjectChapterRequest("R02", "Terminaciones", null, 2)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single(c => c.Code == "R02");
            var sub2 = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters/{ch2.Id}/subchapters",
                new CreateProjectSubChapterRequest("R02.01", "Pintura", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single(c => c.Id == ch2.Id).SubChapters.Single();
            var item2 = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{sub2.Id}/items",
                new CreateProjectItemRequest("R02.01.001", "Pintura Látex", "m2", 100m, "Interior", 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single(c => c.Id == ch2.Id).SubChapters[0].Items.Single();
            await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item2.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0002", "Material", "Pintura", "lt", "ARS", 1_000m, 1m, 0m));

            // 3. Freeze version -> Issue CERT-001 (50% of item1 = 100,000 ARS in 2027-01) + register actual expense (80,000 ARS in 2027-01)
            (await client.PostAsync($"/api/projects/{projectId}/versions/{versionId}/freeze", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            var certRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/certificates",
                new CreateCertificateRequest(
                    versionId, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 1),
                    null, null, null, null, null, null, null, 0m, 0m, false, false, null,
                    [new CertificateLineInput(item1.Id, 50m)]));
            certRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var cert = await certRes.Content.ReadFromJsonAsync<WorkCertificateDto>();
            (await client.PostAsync($"/api/projects/{projectId}/certificates/{cert!.Id}/issue", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            var expRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/actual-expenses",
                new CreateActualExpenseRequest(
                    versionId, item1.Id, null, new DateOnly(2027, 1, 20), null, null, "FC-100",
                    40m, 80_000m, "ARS", 1_000m, "MATERIAL", "Pago platea"));
            expRes.StatusCode.Should().Be(HttpStatusCode.Created);

            // 4. Autogenerate Gantt from chapters (starting 2027-01-01, 31 days each)
            var autoRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/autogenerate",
                new AutoGenerateGanttRequest(new DateOnly(2027, 1, 1), "CHAPTERS", 31));
            autoRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var gantt = await autoRes.Content.ReadFromJsonAsync<GanttChartDto>();
            gantt!.Tasks.Should().HaveCount(2);
            var t1 = gantt.Tasks[0];
            var t2 = gantt.Tasks[1];
            t1.TaskCode.Should().Be("T01");
            t1.ProjectChapterId.Should().Be(ch1.Id);
            t1.CertifiedProgressPercent.Should().Be(50.0000m);
            t2.TaskCode.Should().Be("T02");
            t2.PredecessorTaskId.Should().Be(t1.Id);

            // 5. Reject circular dependency T01 -> T02 when T02 -> T01
            var cycleRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/{t1.Id}",
                new UpdateScheduleTaskRequest(
                    t1.Name, t1.StartDate, t1.EndDate, 0m, t1.ProjectChapterId, null, null, t2.Id, 1));
            cycleRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // 6. Reject deleting T01 while T02 depends on it
            var delConflict = await client.DeleteAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/{t1.Id}");
            delConflict.StatusCode.Should().Be(HttpStatusCode.Conflict);

            // 7. Create & delete a standalone milestone task T03
            var createT3 = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt",
                new CreateScheduleTaskRequest(
                    null, "Hito Entrega", new DateOnly(2027, 3, 5), new DateOnly(2027, 3, 10),
                    0m, null, null, null, t2.Id, 3));
            createT3.StatusCode.Should().Be(HttpStatusCode.Created);
            var t3 = await createT3.Content.ReadFromJsonAsync<ScheduleTaskDto>();
            t3!.TaskCode.Should().Be("T03");

            (await client.DeleteAsync($"/api/projects/{projectId}/versions/{versionId}/gantt/{t3.Id}"))
                .StatusCode.Should().Be(HttpStatusCode.NoContent);

            // 8. Query Investment Curve (BASE + NONE) -> exact penny quadrature
            var baseCurveRes = await client.GetAsync(
                $"/api/projects/{projectId}/versions/{versionId}/investment-curve?currency=BASE&indexType=NONE");
            baseCurveRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var baseCurve = await baseCurveRes.Content.ReadFromJsonAsync<InvestmentCurveDto>();
            baseCurve!.BudgetDirectTotal.Should().Be(300_000.0000m);
            baseCurve.ScheduledPlannedTotal.Should().Be(300_000.0000m);
            baseCurve.Points.Sum(p => p.PlannedMonthly).Should().Be(300_000.0000m);
            baseCurve.CertifiedTotal.Should().Be(100_000.0000m);
            baseCurve.ActualPaidTotal.Should().Be(80_000.0000m);

            // 9. Query Investment Curve (BASE + ICC, basePeriod=2027-01)
            var iccCurveRes = await client.GetAsync(
                $"/api/projects/{projectId}/versions/{versionId}/investment-curve?currency=BASE&indexType=ICC&basePeriod=2027-01");
            iccCurveRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var iccCurve = await iccCurveRes.Content.ReadFromJsonAsync<InvestmentCurveDto>();
            iccCurve!.IndexType.Should().Be("ICC");
            iccCurve.BaseIndexPeriodCode.Should().Be("2027-01");
            iccCurve.PlannedAdjustedTotal.Should().BeGreaterThan(300_000.0000m);

            // 10. Query Investment Curve (SECONDARY = USD)
            var usdCurveRes = await client.GetAsync(
                $"/api/projects/{projectId}/versions/{versionId}/investment-curve?currency=SECONDARY&indexType=NONE");
            usdCurveRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var usdCurve = await usdCurveRes.Content.ReadFromJsonAsync<InvestmentCurveDto>();
            usdCurve!.CurrencyCode.Should().Be("USD");
            usdCurve.Points.Sum(p => p.PlannedMonthly).Should().Be(usdCurve.BudgetDirectTotal);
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

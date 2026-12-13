using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Economics;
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

public sealed class PlanningCpmAndCrewApuSyncIntegrationTests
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
    public async Task CrewBottleneck_CpmDependencies_CalendarHolidays_AutoSyncsApuAndBlocksFrozenVersion()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();
            var token = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // 1. Create exchange rate 1000 ARS/USD & empty project
            var fxRes = await client.PostAsJsonAsync(
                "/api/economics/exchange-rates",
                new CreateExchangeRateRequest("TENANT", "ARS", "USD", new DateOnly(2026, 6, 1), 1_000m, "MEP", "PLAN-01 Test"));
            fxRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var fx = await fxRes.Content.ReadFromJsonAsync<ExchangeRateDto>();

            var projRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Vivienda CPM PLAN-01",
                    "Rosario",
                    120m,
                    15m,
                    "Comitente PLAN-01",
                    "20-33445566-7",
                    "Bv. Oroño 800",
                    "plan01@test.local",
                    180,
                    30,
                    "Avance mensual",
                    null,
                    null,
                    "ARS",
                    "USD",
                    []));
            projRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var project = await projRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var versionId = project.SelectedVersion.Id;

            (await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/exchange-rate",
                new AssignVersionExchangeRateRequest(fx!.Id)))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            // 2. Build 1 chapter, 1 subchapter, 2 items with explicit Official/Helper productivity
            var chRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters",
                new CreateProjectChapterRequest(null, "Estructura y Albañilería", null, 1));
            chRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var tree = await chRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var chapterId = tree!.Chapters[0].Id;

            var subRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters/{chapterId}/subchapters",
                new CreateProjectSubChapterRequest(null, "Rubro Obra Gruesa", null, 1));
            subRes.StatusCode.Should().Be(HttpStatusCode.Created);
            tree = await subRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var subId = tree!.Chapters[0].SubChapters[0].Id;

            // Item 1: Q = 24 m2, 1.0 hOf/m2, 1.0 hAy/m2 -> 1 Of + 1 Ay @ 8h = 3.000000 exact workdays
            var item1Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{subId}/items",
                new CreateProjectItemRequest(
                    null,
                    "Mampostería Ladrillo Común 0.30",
                    "m2",
                    24m,
                    "Muro portante",
                    1,
                    LaborTrade: "ALBANILERIA",
                    CrewComposition: "1 Oficial + 1 Ayudante",
                    StandardLaborHoursPerUnit: 2.0m,
                    LaborConditioningFactor: 1.0m,
                    OfficialHoursPerUnit: 1.0m,
                    HelperHoursPerUnit: 1.0m,
                    DefaultOfficials: 1,
                    DefaultHelpers: 1,
                    RecommendedMaxCrews: 2,
                    TechnicalLagDays: 0,
                    ProductivitySourceReference: "Chandías / CAPSF"));
            item1Res.StatusCode.Should().Be(HttpStatusCode.Created);
            tree = await item1Res.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var item1 = tree!.Chapters[0].SubChapters[0].Items[0];

            // Item 2: Q = 16 m2, 1.0 hOf/m2, 1.0 hAy/m2 -> 1 Of + 1 Ay @ 8h = 2.000000 exact workdays
            var item2Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{subId}/items",
                new CreateProjectItemRequest(
                    null,
                    "Revoque Grueso Exterior",
                    "m2",
                    16m,
                    "Revoque impermeable",
                    2,
                    LaborTrade: "REVOQUES_YESERIA",
                    CrewComposition: "1 Oficial + 1 Ayudante",
                    StandardLaborHoursPerUnit: 2.0m,
                    LaborConditioningFactor: 1.0m,
                    OfficialHoursPerUnit: 1.0m,
                    HelperHoursPerUnit: 1.0m,
                    DefaultOfficials: 1,
                    DefaultHelpers: 1,
                    RecommendedMaxCrews: 2,
                    TechnicalLagDays: 7,
                    ProductivitySourceReference: "Chandías / CAPSF"));
            item2Res.StatusCode.Should().Be(HttpStatusCode.Created);
            tree = await item2Res.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var item2 = tree!.Chapters[0].SubChapters[0].Items[1];

            // Add MO-0001 (Oficial, 10,000 ARS/h) and MO-0002 (Ayudante, 6,000 ARS/h) to Item 1
            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item1.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MO-0001", "Labor", "Oficial Albañil", "hs", "ARS", 10_000m, 1.0m, 0m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item1.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MO-0002", "Labor", "Ayudante Albañil", "hs", "ARS", 6_000m, 1.0m, 0m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            // Add MO-0001 to Item 2 (10,000 ARS/h)
            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item2.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MO-0001", "Labor", "Oficial Albañil", "hs", "ARS", 10_000m, 1.0m, 0m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            // 3. Configure Work Calendar (Mon-Fri, 8h/day, start Mon 2026-06-01) and add Holiday Wed 2026-06-03
            var calRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/calendar",
                new UpdateWorkCalendarRequest(8.0000m, false, new DateOnly(2026, 6, 1)));
            calRes.StatusCode.Should().Be(HttpStatusCode.OK);

            var holRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/holidays",
                new CreateProjectWorkHolidayRequest(new DateOnly(2026, 6, 3), "Feriado Local de Prueba"));
            holRes.StatusCode.Should().Be(HttpStatusCode.Created);

            var holidaysList = await client.GetFromJsonAsync<List<ProjectWorkHolidayDto>>($"/api/projects/{projectId}/holidays");
            holidaysList.Should().ContainSingle(h => h.HolidayDate == new DateOnly(2026, 6, 3));

            // 4. Create CHAPTER_SUMMARY + T01 (Item 1, 1 Of + 1 Ay) + T02 (Item 2, 1 Of + 1 Ay, FS + 7d curing lag from T01)
            var sumTaskRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt",
                new CreateScheduleTaskRequest(
                    "R01", "Resumen Obra Gruesa", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), 0m,
                    chapterId, null, null, null, 1,
                    TaskLevel: "CHAPTER_SUMMARY", IsManualDateOverride: false));
            sumTaskRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var sumTask = await sumTaskRes.Content.ReadFromJsonAsync<ScheduleTaskDto>();

            var t1Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt",
                new CreateScheduleTaskRequest(
                    "T01", "Mampostería", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 3), 0m,
                    null, null, item1.Id, null, 2,
                    TaskLevel: "ITEM", ParentSummaryTaskId: sumTask!.Id,
                    AssignedOfficials: 1, AssignedHelpers: 1, IsManualDateOverride: false));
            t1Res.StatusCode.Should().Be(HttpStatusCode.Created);
            var t1 = await t1Res.Content.ReadFromJsonAsync<ScheduleTaskDto>();

            // T01 runs 3 workdays starting Mon 2026-06-01 skipping holiday Wed 2026-06-03 -> Mon 1, Tue 2, Thu 4!
            t1!.ScheduledDurationDays.Should().Be(3);
            t1.StartDate.Should().Be(new DateOnly(2026, 6, 1));
            t1.EndDate.Should().Be(new DateOnly(2026, 6, 4));
            t1.IsCritical.Should().BeTrue();

            var t2Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt",
                new CreateScheduleTaskRequest(
                    "T02", "Revoque Grueso", new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 8), 0m,
                    null, null, item2.Id, null, 3,
                    TaskLevel: "ITEM", ParentSummaryTaskId: sumTask.Id,
                    AssignedOfficials: 1, AssignedHelpers: 1, IsManualDateOverride: false,
                    Dependencies: [new ScheduleTaskDependencyInput(t1.Id, "FS", 7, true, false)]));
            t2Res.StatusCode.Should().Be(HttpStatusCode.Created);
            var t2 = await t2Res.Content.ReadFromJsonAsync<ScheduleTaskDto>();
            t2!.EarlyStartWorkDay.Should().Be(10); // 3 + 7 curing lag
            t2.EarlyFinishWorkDay.Should().Be(12); // 10 + 2 workdays
            t2.IsCritical.Should().BeTrue();
            t2.Dependencies.Should().ContainSingle(d => d.PredecessorTaskId == t1.Id && d.DependencyType == "FS" && d.LagDays == 7);

            // 5. Reject circular dependency T01 -> T02 with exact cycle path in HTTP 400
            var cycleRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/{t1.Id}",
                new UpdateScheduleTaskRequest(
                    t1.Name, t1.StartDate, t1.EndDate, 0m, null, null, item1.Id, null, 2,
                    TaskLevel: "ITEM", ParentSummaryTaskId: sumTask.Id,
                    AssignedOfficials: 1, AssignedHelpers: 1, IsManualDateOverride: false,
                    Dependencies: [new ScheduleTaskDependencyInput(t2.Id, "FS", 0, false, true)]));
            cycleRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var cycleBody = await cycleRes.Content.ReadAsStringAsync();
            cycleBody.Should().Contain("T01 -> T02 -> T01");

            // 6. Change T01 crew to imbalanced 1 Of + 3 Ay -> triggers Option A bottleneck & automatic APU labor sync!
            // Helper billed hours jump from 1.000000 to (3 * 3 * 8) / 24 = 3.000000 hs/m2
            // Delta = 24 m2 * (3.0 - 1.0) hs/m2 * 6,000 ARS/h = +288,000.0000 ARS (+288.0000 USD)
            var crewRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/tasks/{t1.Id}/crew",
                new UpdateTaskCrewRequest(AssignedOfficials: 1, AssignedHelpers: 3));
            crewRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var ganttAfterCrew = await crewRes.Content.ReadFromJsonAsync<GanttChartDto>();

            ganttAfterCrew!.LaborCostDeltaBase.Should().Be(288_000.0000m);
            ganttAfterCrew.LaborCostDeltaSecondary.Should().Be(288.0000m);
            ganttAfterCrew.CriticalPathTaskCodes.Should().Equal("T01", "T02");
            ganttAfterCrew.DailyWorkforceHistogram.Should().NotBeEmpty();
            ganttAfterCrew.DailyWorkforceHistogram![0].TotalOfficials.Should().Be(1);
            ganttAfterCrew.DailyWorkforceHistogram[0].TotalHelpers.Should().Be(3);

            var updatedT1 = ganttAfterCrew.Tasks.Single(t => t.Id == t1.Id);
            updatedT1.IsCrewImbalanced.Should().BeTrue();
            updatedT1.IsOverSaturated.Should().BeTrue();

            var updatedSummary = ganttAfterCrew.Tasks.Single(t => t.Id == sumTask.Id);
            updatedSummary.StartDate.Should().Be(updatedT1.StartDate);
            updatedSummary.EndDate.Should().Be(ganttAfterCrew.Tasks.Single(t => t.Id == t2.Id).EndDate);
            updatedSummary.IsCritical.Should().BeTrue();

            // Verify persisted APU line Yield & recalculated budget tree + investment curve quadrature (no double-counting summary!)
            var refreshedTree = await client.GetFromJsonAsync<CalculatedBudgetTreeDto>(
                $"/api/projects/{projectId}/versions/{versionId}/tree");
            var refreshedItem1 = refreshedTree!.Chapters[0].SubChapters[0].Items.Single(i => i.Id == item1.Id);
            var helperLine = refreshedItem1.Lines.Single(l => l.ResourceCode == "MO-0002");
            helperLine.ConsumptionPerUnit.Should().Be(3.000000m);
            refreshedItem1.LaborUnitCost.Should().Be(28_000.0000m); // 1*10,000 + 3*6,000
            refreshedItem1.ItemDirectTotal.Should().Be(672_000.0000m); // 24 * 28,000

            var curve = await client.GetFromJsonAsync<InvestmentCurveDto>(
                $"/api/projects/{projectId}/versions/{versionId}/investment-curve?currency=BASE&indexType=NONE");
            curve!.ScheduledPlannedTotal.Should().Be(curve.BudgetDirectTotal);
            curve.Points.Sum(p => p.PlannedMonthly).Should().Be(curve.BudgetDirectTotal);

            // 7. Toggle IncludeSaturdays = true -> calendar compresses end date
            var beforeEnd = ganttAfterCrew.ProjectEndDate;
            var satRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/calendar",
                new UpdateWorkCalendarRequest(8.0000m, true, new DateOnly(2026, 6, 1)));
            satRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var satGantt = await satRes.Content.ReadFromJsonAsync<GanttChartDto>();
            satGantt!.IncludeSaturdays.Should().BeTrue();
            satGantt.ProjectEndDate.Should().BeBefore(beforeEnd!.Value);

            // 8. Freeze v1 -> crew, calendar, and holiday mutations MUST return 409 Conflict
            (await client.PostAsync($"/api/projects/{projectId}/versions/{versionId}/freeze", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            var frozenCrewRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/tasks/{t1.Id}/crew",
                new UpdateTaskCrewRequest(AssignedOfficials: 2, AssignedHelpers: 2));
            frozenCrewRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

            var frozenCalRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/calendar",
                new UpdateWorkCalendarRequest(9.0000m, false, new DateOnly(2026, 6, 1)));
            frozenCalRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

            var frozenHolRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/holidays",
                new CreateProjectWorkHolidayRequest(new DateOnly(2026, 6, 15), "Feriado bloqueado"));
            frozenHolRes.StatusCode.Should().Be(HttpStatusCode.Conflict);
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

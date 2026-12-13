using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Catalog;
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

public sealed class PlanningPhase02EndpointsIntegrationTests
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
    public async Task SeederV2_AutogenerateHumedaConstructiveCpm_CrewImpact_Saturdays_DependenciesAndReset()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();
            var token = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // 1. Verify exact v2 seeding counts per typology directly in PostgreSQL 19
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ArchBudgetDbContext>();
                var templates = await db.CatalogTemplates.IgnoreQueryFilters()
                    .Where(t => t.TenantId == null)
                    .ToDictionaryAsync(t => t.Code, StringComparer.Ordinal);

                var chDepsByTemplate = await db.CatalogChapterDependencies.IgnoreQueryFilters()
                    .Where(d => d.TenantId == null)
                    .GroupBy(d => d.TemplateId)
                    .Select(g => new { g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.Key, x => x.Count);

                var itemDepsByTemplate = await db.CatalogItemDependencies.IgnoreQueryFilters()
                    .Where(d => d.TenantId == null)
                    .GroupBy(d => d.TemplateId)
                    .Select(g => new { g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.Key, x => x.Count);

                chDepsByTemplate[templates["HUMEDA"].Id].Should().Be(41);
                chDepsByTemplate[templates["METAL"].Id].Should().Be(23);
                chDepsByTemplate[templates["MADERA"].Id].Should().Be(21);
                chDepsByTemplate[templates["PAISAJISMO"].Id].Should().Be(20);
                chDepsByTemplate[templates["INTERIORISMO"].Id].Should().Be(24);
                chDepsByTemplate.Values.Sum().Should().Be(129);

                itemDepsByTemplate[templates["HUMEDA"].Id].Should().Be(41);
                itemDepsByTemplate[templates["METAL"].Id].Should().Be(20);
                itemDepsByTemplate[templates["MADERA"].Id].Should().Be(6);
                itemDepsByTemplate[templates["PAISAJISMO"].Id].Should().Be(12);
                itemDepsByTemplate[templates["INTERIORISMO"].Id].Should().Be(4);
                itemDepsByTemplate.Values.Sum().Should().Be(83);
            }

            // 2. Create a full HUMEDA project (21 chapters, 170 items)
            var catalogTemplates = await client.GetFromJsonAsync<List<CatalogTemplateSummaryDto>>("/api/catalog/templates?scope=global");
            var humeda = catalogTemplates!.Single(t => t.Code == "HUMEDA");

            var fxRes = await client.PostAsJsonAsync(
                "/api/economics/exchange-rates",
                new CreateExchangeRateRequest("TENANT", "ARS", "USD", new DateOnly(2026, 7, 1), 1_000m, "MEP", "PLAN-02"));
            fxRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var fx = await fxRes.Content.ReadFromJsonAsync<ExchangeRateDto>();

            var projRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Residencia Húmeda PLAN-02", "Rosario", 210m, 35m, "Estudio Comitente",
                    "30-70998877-1", "Bv. Oroño 1200", "plan02@test.local",
                    240, 30, "Certificación mensual", "", "", "ARS", "USD", [humeda.Id]));
            projRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var project = (await projRes.Content.ReadFromJsonAsync<ProjectDetailDto>())!;
            var projectId = project.Id;
            var versionId = project.SelectedVersion.Id;

            (await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/exchange-rate",
                new AssignVersionExchangeRateRequest(fx!.Id)))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            // Give substantial quantity & labor APU lines to a critical item in R03 (Estructura H°A°) so crew scaling clearly reduces days
            var initialTree = (await client.GetFromJsonAsync<CalculatedBudgetTreeDto>(
                $"/api/projects/{projectId}/versions/{versionId}/tree"))!;
            var r03Chapter = initialTree.Chapters.Single(c => c.Code == "R03");
            var r03TargetItem = r03Chapter.SubChapters[0].Items[0];

            (await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{r03TargetItem.Id}",
                new UpdateBudgetItemRequest(
                    r03TargetItem.Code,
                    r03TargetItem.Name,
                    r03TargetItem.Unit,
                    Quantity: 120m,
                    r03TargetItem.TechnicalDescription,
                    OfficialHoursPerUnit: 2.0m,
                    HelperHoursPerUnit: 2.0m,
                    DefaultOfficials: 1,
                    DefaultHelpers: 1,
                    RecommendedMaxCrews: 3)))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{r03TargetItem.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MO-0001", "Labor", "Oficial Armador H°A°", "hs", "ARS", 12_000m, 2.0m, 0m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{r03TargetItem.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MO-0002", "Labor", "Ayudante H°A°", "hs", "ARS", 7_000m, 2.0m, 0m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            // 3. Autogenerate constructive Gantt (CHAPTER_WITH_ITEMS) starting Monday 2026-07-06
            var autoRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/autogenerate",
                new AutoGenerateGanttRequest(
                    StartDate: new DateOnly(2026, 7, 6),
                    Level: "CHAPTER_WITH_ITEMS",
                    DefaultDurationDays: 5,
                    SyncLaborToApu: true,
                    ReplaceExisting: true));
            autoRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var gantt = (await autoRes.Content.ReadFromJsonAsync<GanttChartDto>())!;

            // Verify 21 CHAPTER_SUMMARY + 170 ITEM tasks = 191 tasks
            gantt.Tasks.Count(t => t.TaskLevel == "CHAPTER_SUMMARY").Should().Be(21);
            gantt.Tasks.Count(t => t.TaskLevel == "ITEM").Should().Be(170);
            gantt.Tasks.Should().HaveCount(191);

            // Verify constructive chapter + item precedences (41 + 41 = 82) including concrete curing lags
            var allDeps = gantt.Tasks.SelectMany(t => t.Dependencies ?? []).ToList();
            allDeps.Should().HaveCount(82);
            allDeps.Should().OnlyContain(d => d.IsFromTemplate && !d.IsManualOverride);

            var r03Summary = gantt.Tasks.Single(t => t.TaskLevel == "CHAPTER_SUMMARY" && t.LinkedBudgetCode == "R03");
            var r07Summary = gantt.Tasks.Single(t => t.TaskLevel == "CHAPTER_SUMMARY" && t.LinkedBudgetCode == "R07");
            r07Summary.Dependencies.Should().Contain(d =>
                d.PredecessorTaskId == r03Summary.Id && d.DependencyType == "FS" && d.LagDays == 14);

            // Verify global KPIs & Critical Path & Rounding Slack & Daily Workforce Histogram
            gantt.TotalWorkingDays.Should().BeGreaterThan(30);
            gantt.TotalCalendarDays.Should().BeGreaterThan(gantt.TotalWorkingDays);
            gantt.TotalRoundingSlackDays.Should().BeGreaterThan(0m);
            gantt.CriticalTaskCount.Should().BeGreaterThan(0);
            gantt.PeakOfficials.Should().BeGreaterThan(0);
            gantt.PeakHelpers.Should().BeGreaterThan(0);
            gantt.DailyWorkforceHistogram.Should().NotBeEmpty();

            // 4. Scale up balanced crew on r03TargetItem (1 Of + 1 Ay -> 2 Of + 2 Ay) via PUT .../tasks/{taskId}/crew
            // Q=120, 2h/u = 240h -> 1 Of+1 Ay = 30 workdays (Critical Path!) -> 2 Of+2 Ay = 15 workdays (compresses project CPM!)
            var r03ItemTask = gantt.Tasks.Single(t => t.ProjectItemId == r03TargetItem.Id);
            r03ItemTask.ScheduledDurationDays.Should().Be(30);
            r03ItemTask.IsCritical.Should().BeTrue();

            var scaleUpRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/tasks/{r03ItemTask.Id}/crew",
                new UpdateTaskCrewRequest(AssignedOfficials: 2, AssignedHelpers: 2));
            scaleUpRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var afterScaleUp = (await scaleUpRes.Content.ReadFromJsonAsync<GanttChartDto>())!;

            var scaledTask = afterScaleUp.Tasks.Single(t => t.Id == r03ItemTask.Id);
            scaledTask.ScheduledDurationDays.Should().Be(15);
            afterScaleUp.TotalWorkingDays.Should().BeLessThan(gantt.TotalWorkingDays);
            afterScaleUp.DurationDeltaWorkingDays.Should().BeLessThan(0);

            // 5. Imbalanced crew (1 Of + 3 Ay) increases MO APU cost & updates InvestmentCurve!
            // 1 Of takes 30d, 3 Ay paid for 30d = 720h -> 720/120 = 6.0 hs/u (was 2.0 hs/u)
            // Delta = 120 * (6 - 2) * 7,000 = +3,360,000 ARS (+3,360 USD)
            var imbalancedRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/tasks/{r03ItemTask.Id}/crew",
                new UpdateTaskCrewRequest(AssignedOfficials: 1, AssignedHelpers: 3));
            imbalancedRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var afterImbalanced = (await imbalancedRes.Content.ReadFromJsonAsync<GanttChartDto>())!;

            afterImbalanced.LaborCostDeltaBase.Should().Be(3_360_000.0000m);
            afterImbalanced.LaborCostDeltaSecondary.Should().Be(3_360.0000m);
            afterImbalanced.ImbalancedCrewTaskCount.Should().BeGreaterThan(0);

            var curve = (await client.GetFromJsonAsync<InvestmentCurveDto>(
                $"/api/projects/{projectId}/versions/{versionId}/investment-curve?currency=BASE&indexType=NONE"))!;
            curve.BudgetDirectTotal.Should().Be(afterImbalanced.BudgetDirectTotalPrimary);
            curve.Points.Sum(p => p.PlannedMonthly).Should().Be(curve.BudgetDirectTotal);

            // ApplyRecommendedCrew resets back to 1 Of + 1 Ay
            var resetCrewRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/tasks/{r03ItemTask.Id}/crew",
                new UpdateTaskCrewRequest(0, 0, ApplyRecommendedCrew: true));
            resetCrewRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var afterResetCrew = (await resetCrewRes.Content.ReadFromJsonAsync<GanttChartDto>())!;
            afterResetCrew.Tasks.Single(t => t.Id == r03ItemTask.Id).AssignedOfficials.Should().Be(1);
            afterResetCrew.Tasks.Single(t => t.Id == r03ItemTask.Id).AssignedHelpers.Should().Be(1);

            // 6. Toggle IncludeSaturdays: false -> true with holidays via PUT /gantt/calendar -> shortens calendar end date
            var beforeEndDate = afterResetCrew.ProjectEndDate!.Value;
            var satRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/calendar",
                new UpdateWorkCalendarRequest(
                    WorkdayHours: 8.0000m,
                    IncludeSaturdays: true,
                    ProjectStartDate: new DateOnly(2026, 7, 6),
                    Holidays: [new CreateProjectWorkHolidayRequest(new DateOnly(2026, 7, 9), "Día de la Independencia")]));
            satRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var satGantt = (await satRes.Content.ReadFromJsonAsync<GanttChartDto>())!;
            satGantt.IncludeSaturdays.Should().BeTrue();
            satGantt.Holidays.Should().ContainSingle(h => h.HolidayDate == new DateOnly(2026, 7, 9));
            satGantt.ProjectEndDate!.Value.Should().BeBefore(beforeEndDate);

            // 7. Edit N:M manual dependencies via PUT .../tasks/{taskId}/dependencies & reject cycle with HTTP 400
            var r01Summary = satGantt.Tasks.Single(t => t.TaskLevel == "CHAPTER_SUMMARY" && t.LinkedBudgetCode == "R01");
            var r02Summary = satGantt.Tasks.Single(t => t.TaskLevel == "CHAPTER_SUMMARY" && t.LinkedBudgetCode == "R02");

            var editDepsRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/tasks/{r07Summary.Id}/dependencies",
                new UpdateTaskDependenciesRequest(
                [
                    new ScheduleTaskDependencyInput(r03Summary.Id, "FS", 20),
                    new ScheduleTaskDependencyInput(r02Summary.Id, "SS", 2)
                ]));
            editDepsRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var afterManualDeps = (await editDepsRes.Content.ReadFromJsonAsync<GanttChartDto>())!;
            var editedR07 = afterManualDeps.Tasks.Single(t => t.Id == r07Summary.Id);
            editedR07.Dependencies.Should().HaveCount(2);
            editedR07.Dependencies.Should().OnlyContain(d => d.IsManualOverride && !d.IsFromTemplate);

            // Attempt circular dependency R01 -> R07 (since R01 -> ... -> R03 -> R07) -> MUST return 400 Bad Request
            var cycleRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/tasks/{r01Summary.Id}/dependencies",
                new UpdateTaskDependenciesRequest([new ScheduleTaskDependencyInput(r07Summary.Id, "FS", 0)]));
            cycleRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await cycleRes.Content.ReadAsStringAsync()).Should().Contain("Dependencia circular");

            // 8. POST /gantt/reset-default-dependencies restores all 82 catalog precedences (overwriting manual override)
            var resetDepsRes = await client.PostAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/reset-default-dependencies",
                null);
            resetDepsRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var afterResetDeps = (await resetDepsRes.Content.ReadFromJsonAsync<GanttChartDto>())!;
            var restoredAllDeps = afterResetDeps.Tasks.SelectMany(t => t.Dependencies ?? []).ToList();
            restoredAllDeps.Should().HaveCount(82);
            restoredAllDeps.Should().OnlyContain(d => d.IsFromTemplate && !d.IsManualOverride);
            afterResetDeps.Tasks.Single(t => t.Id == r07Summary.Id).Dependencies
                .Should().Contain(d => d.PredecessorTaskId == r03Summary.Id && d.LagDays == 14);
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

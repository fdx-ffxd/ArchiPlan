using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Catalog;
using ArchBudget.Application.Certificates;
using ArchBudget.Application.Economics;
using ArchBudget.Application.Execution;
using ArchBudget.Application.Financials;
using ArchBudget.Application.Planning;
using ArchBudget.Application.Projects;
using ArchBudget.Infrastructure.Persistence;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UglyToad.PdfPig;
using Xunit;

namespace ArchBudget.IntegrationTests;

public sealed class FullPlatformEndToEndTests
{
    private static async Task<(WebApplicationFactory<Program> Factory, SqliteConnection? Sqlite)> CreateFactoryAsync()
    {
        var postgresConnection = Environment.GetEnvironmentVariable("ARCHBUDGET_TEST_POSTGRES_CONNECTION");
        SqliteConnection? sqlite = null;

        if (string.IsNullOrWhiteSpace(postgresConnection))
        {
            sqlite = new SqliteConnection("DataSource=:memory:");
            await sqlite.OpenAsync();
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
                            options.UseSqlite(sqlite!));
                    }
                });
            });

        await TestDatabaseInitializer.ResetAndSeedAsync(factory.Services);

        return (factory, sqlite);
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var token = await res.Content.ReadFromJsonAsync<AuthTokenResponse>();
        return token!.AccessToken;
    }

    private static string ExtractPdfText(byte[] bytes)
    {
        using var doc = PdfDocument.Open(bytes);
        var sb = new StringBuilder();
        foreach (var page in doc.GetPages())
        {
            sb.AppendLine(page.Text);
        }
        return sb.ToString();
    }

    [Fact]
    public async Task FullNineStepArchitectureSaaSWorkflow_EndToEnd()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();

            // =========================================================================
            // STEP 1: Health + Admin Login & Admin Panel + Professional Login (403 Admin)
            // =========================================================================
            (await client.GetAsync("/api/health")).StatusCode.Should().Be(HttpStatusCode.OK);

            var adminToken = await LoginAsync(client, "admin@archiplan.local", "Admin1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            (await client.GetAsync("/api/admin/tenants")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await client.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await client.GetAsync("/api/admin/audit-logs")).StatusCode.Should().Be(HttpStatusCode.OK);

            var profToken = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", profToken);
            (await client.GetAsync("/api/admin/tenants")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // =========================================================================
            // STEP 2: Create Project from Presets HUMEDA + INTERIORISMO
            // =========================================================================
            var templates = await client.GetFromJsonAsync<List<CatalogTemplateSummaryDto>>("/api/catalog/templates");
            templates.Should().NotBeNull();
            var humeda = templates!.Single(t => string.Equals(t.Typology, "HUMEDA", StringComparison.OrdinalIgnoreCase));
            var interiorismo = templates!.Single(t => string.Equals(t.Typology, "INTERIORISMO", StringComparison.OrdinalIgnoreCase));

            var createProjectRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Residencia E2E Integral",
                    "Vicente López, PBA",
                    280m,
                    45m,
                    "Familia Arquitectura E2E",
                    "20-30111222-4",
                    "Av. Maipú 1500",
                    "comitente@e2e.ar",
                    240,
                    30,
                    "Anticipo 30%, certificados mensuales",
                    "No incluye derechos municipales",
                    "Especificación técnica E2E",
                    "ARS",
                    "USD",
                    [humeda.Id, interiorismo.Id]));
            createProjectRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var project = await createProjectRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var versionId = project.SelectedVersion.Id;

            var tree = await client.GetFromJsonAsync<CalculatedBudgetTreeDto>(
                $"/api/projects/{projectId}/versions/{versionId}/tree");
            tree!.Chapters.Count.Should().BeGreaterThanOrEqualTo(2);

            // =========================================================================
            // STEP 3: Edit Takeoff & APU + Dated Exchange Rate + ICC Price Indices
            // =========================================================================
            var firstItem = tree.Chapters[0].SubChapters[0].Items[0];
            var updateItemRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{firstItem.Id}",
                new UpdateBudgetItemRequest(
                    firstItem.Code,
                    firstItem.Name,
                    firstItem.Unit,
                    120.0000m,
                    "Cómputo actualizado E2E",
                    OfficialHoursPerUnit: 0.500000m,
                    HelperHoursPerUnit: 0.500000m,
                    DefaultOfficials: 1,
                    DefaultHelpers: 1,
                    RecommendedMaxCrews: 2));
            updateItemRes.StatusCode.Should().Be(HttpStatusCode.OK);

            var addApuRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{firstItem.Id}/resources",
                new CreateProjectItemResourceRequest(
                    null,
                    "MAT-0001",
                    "Material",
                    "Insumo Base E2E",
                    "m2",
                    "ARS",
                    15_000m,
                    1.250000m,
                    8.0000m));
            addApuRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var treeAfterApu = await addApuRes.Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>();
            var firstResource = treeAfterApu!.Chapters[0].SubChapters[0].Items[0].Lines.Single();

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{firstItem.Id}/resources",
                new CreateProjectItemResourceRequest(
                    null,
                    "MO-0001",
                    "Labor",
                    "Oficial Albañil E2E",
                    "hs",
                    "ARS",
                    10_000m,
                    0.500000m,
                    0.0000m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{firstItem.Id}/resources",
                new CreateProjectItemResourceRequest(
                    null,
                    "MO-0002",
                    "Labor",
                    "Ayudante Albañil E2E",
                    "hs",
                    "ARS",
                    6_000m,
                    0.500000m,
                    0.0000m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            // Also price an item in the final chapter (executes in Feb+ 2027 after curing lags) so ICC Feb indexation applies
            var laterChapterItem = treeAfterApu.Chapters[^1].SubChapters[0].Items[0];
            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{laterChapterItem.Id}/resources",
                new CreateProjectItemResourceRequest(
                    null,
                    "MO-0003",
                    "Labor",
                    "Cuadrilla Terminación E2E",
                    "hs",
                    "ARS",
                    8_000m,
                    5.000000m,
                    0.0000m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            var fxRes = await client.PostAsJsonAsync(
                "/api/economics/exchange-rates",
                new CreateExchangeRateRequest("TENANT", "ARS", "USD", new DateOnly(2027, 1, 5), 1_250.000000m, "MEP", "BCRA E2E"));
            fxRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var fx = await fxRes.Content.ReadFromJsonAsync<ExchangeRateDto>();

            (await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/exchange-rate",
                new AssignVersionExchangeRateRequest(fx!.Id)))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            (await client.PostAsJsonAsync(
                "/api/economics/indices",
                new CreatePriceIndexRequest("TENANT", "ICC", 2027, 1, 100.000000m, 0m, "CAC E2E")))
                .StatusCode.Should().Be(HttpStatusCode.Created);
            (await client.PostAsJsonAsync(
                "/api/economics/indices",
                new CreatePriceIndexRequest("TENANT", "ICC", 2027, 2, 112.000000m, 12m, "CAC E2E")))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            // =========================================================================
            // STEP 4: Indirect Costs + Fees -> Verify Client View Shielding vs Professional
            // =========================================================================
            const string SecretBenefitLabel = "Beneficio Privado Estudio E2E";
            const string PublicIndirectLabel = "Costos Indirectos, Gastos Generales y Gestión de Obra";

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/indirect-costs",
                new CreateIndirectCostItemRequest("IND-01", "BENEFICIO", SecretBenefitLabel, "PERCENTAGE_OF_DIRECT", 14m, 1)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            (await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/professional-fees",
                new UpdateProfessionalFeeConfigRequest(
                    "PERCENTAGE", "DIRECT_PLUS_INDIRECT", 8m,
                    "PERCENTAGE_OF_FEES", 10m,
                    "PERCENTAGE_OF_FEES", 5m,
                    PublicIndirectLabel,
                    true)))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            var clientViewRaw = await client.GetStringAsync(
                $"/api/projects/{projectId}/versions/{versionId}/client-view");
            clientViewRaw.Should().Contain(PublicIndirectLabel);
            clientViewRaw.Should().NotContain(SecretBenefitLabel);
            clientViewRaw.Should().NotContain(firstResource.ResourceCode);

            var profView = await client.GetFromJsonAsync<ProfessionalBudgetSummaryDto>(
                $"/api/projects/{projectId}/versions/{versionId}/professional-summary");
            profView!.IndirectCostItems.Should().Contain(i => i.Description == SecretBenefitLabel);
            profView.GrandTotalPrimary.Should().BeGreaterThan(profView.DirectTotalPrimary);

            // =========================================================================
            // STEP 4B (PLAN-04): Constructive Gantt (Chapter+Item), Imbalanced Crew APU Sync & Calendar Toggle
            // =========================================================================
            var ganttAutoRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/autogenerate",
                new AutoGenerateGanttRequest(
                    new DateOnly(2027, 1, 4),
                    "CHAPTER_WITH_ITEMS",
                    10,
                    SyncLaborToApu: true,
                    ReplaceExisting: true));
            ganttAutoRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var ganttAuto = (await ganttAutoRes.Content.ReadFromJsonAsync<GanttChartDto>())!;
            ganttAuto.Tasks.Count(t => t.TaskLevel == "CHAPTER_SUMMARY").Should().Be(tree.Chapters.Count);
            ganttAuto.Tasks.Count(t => t.TaskLevel == "ITEM").Should().BeGreaterThan(0);
            ganttAuto.CriticalTaskCount.Should().BeGreaterThan(0);
            ganttAuto.TotalRoundingSlackDays.Should().BeGreaterThan(0m);

            var treeBeforeCrew = (await client.GetFromJsonAsync<CalculatedBudgetTreeDto>(
                $"/api/projects/{projectId}/versions/{versionId}/tree"))!;
            var laborUnitBefore = treeBeforeCrew.Chapters[0].SubChapters[0].Items[0].LaborUnitCost;

            var firstItemTask = ganttAuto.Tasks.Single(t => t.ProjectItemId == firstItem.Id);
            // 120 m2 * 0.5 h/m2 / 8h = 7.50 raw days -> Ceiling 8 working days, +0.50 rounding slack
            // Switching to imbalanced 1 Of + 3 Ay keeps 8 days and increases billed helper hours -> LaborUnitCost increases!
            var crewRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/tasks/{firstItemTask.Id}/crew",
                new UpdateTaskCrewRequest(AssignedOfficials: 1, AssignedHelpers: 3));
            crewRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var ganttAfterCrew = (await crewRes.Content.ReadFromJsonAsync<GanttChartDto>())!;
            var updatedFirstTask = ganttAfterCrew.Tasks.Single(t => t.Id == firstItemTask.Id);
            updatedFirstTask.ScheduledDurationDays.Should().Be(8);
            updatedFirstTask.RoundingRemainderDays.Should().Be(0.500000m);
            updatedFirstTask.IsCrewImbalanced.Should().BeTrue();
            ganttAfterCrew.LaborCostDeltaBase.Should().BeGreaterThan(0m);

            var treeAfterCrew = (await client.GetFromJsonAsync<CalculatedBudgetTreeDto>(
                $"/api/projects/{projectId}/versions/{versionId}/tree"))!;
            treeAfterCrew.Chapters[0].SubChapters[0].Items[0].LaborUnitCost.Should().BeGreaterThan(laborUnitBefore);

            // Toggle IncludeSaturdays: false -> true and verify calendar end date compresses
            var endBeforeSat = ganttAfterCrew.ProjectEndDate!.Value;
            var satCalRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/calendar",
                new UpdateWorkCalendarRequest(8.0000m, true, new DateOnly(2027, 1, 4)));
            satCalRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var ganttWithSat = (await satCalRes.Content.ReadFromJsonAsync<GanttChartDto>())!;
            ganttWithSat.IncludeSaturdays.Should().BeTrue();
            ganttWithSat.ProjectEndDate!.Value.Should().BeBefore(endBeforeSat);

            // =========================================================================
            // STEP 5: Freeze v1 -> Attempt Edit & Crew Mutation MUST Return 409 Conflict
            // =========================================================================
            (await client.PostAsync($"/api/projects/{projectId}/versions/{versionId}/freeze", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            var blockedEditRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{firstItem.Id}",
                new UpdateBudgetItemRequest(firstItem.Code, "Intento ilegal", firstItem.Unit, 999m, "Bloqueado"));
            blockedEditRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

            var blockedCrewRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/tasks/{firstItemTask.Id}/crew",
                new UpdateTaskCrewRequest(AssignedOfficials: 2, AssignedHelpers: 2));
            blockedCrewRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

            // =========================================================================
            // STEP 6: Register Actual Paid Expense -> Verify Economic & Waste Variance
            // =========================================================================
            var expRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/actual-expenses",
                new CreateActualExpenseRequest(
                    versionId,
                    firstItem.Id,
                    firstResource.Id,
                    new DateOnly(2027, 1, 20),
                    null,
                    "Corralón E2E",
                    "FC-A-0001-00001234",
                    180.0000m,
                    2_900_000m,
                    "ARS",
                    1_250m,
                    "MATERIAL",
                    "Compra real con sobrecosto y desperdicio"));
            expRes.StatusCode.Should().Be(HttpStatusCode.Created);

            var variance = await client.GetFromJsonAsync<ProjectVarianceReportDto>(
                $"/api/projects/{projectId}/versions/{versionId}/variance-report");
            variance!.ActualPaidTotalPrimary.Should().Be(2_900_000.0000m);
            variance.AllResourceWasteVariances.Should().Contain(r => r.ResourceId == firstResource.Id);

            // =========================================================================
            // STEP 7: Issue Certificate CERT-001 + Download Triplicate PDF
            // =========================================================================
            var certCreateRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/certificates",
                new CreateCertificateRequest(
                    versionId,
                    new DateOnly(2027, 1, 1),
                    new DateOnly(2027, 1, 31),
                    new DateOnly(2027, 2, 1),
                    null, null, null, null, null, null, null,
                    5m, 0m, true, true, "Avance E2E",
                    [new CertificateLineInput(firstItem.Id, 60m)]));
            certCreateRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var cert = await certCreateRes.Content.ReadFromJsonAsync<WorkCertificateDto>();
            cert!.CertificateNumber.Should().Be("CERT-001");

            (await client.PostAsync($"/api/projects/{projectId}/certificates/{cert.Id}/issue", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            var triPdfRes = await client.GetAsync(
                $"/api/projects/{projectId}/certificates/{cert.Id}/export/pdf-triplicate");
            triPdfRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var triText = ExtractPdfText(await triPdfRes.Content.ReadAsByteArrayAsync());
            triText.Should().Contain("ORIGINAL");
            triText.Should().Contain("DUPLICADO");
            triText.Should().Contain("TRIPLICADO");
            triText.Should().Contain("CERT-001");

            // =========================================================================
            // STEP 8: Verify Investment Curve (Working-Day Proration + ICC + Exact Quadrature)
            // =========================================================================
            var curve = await client.GetFromJsonAsync<InvestmentCurveDto>(
                $"/api/projects/{projectId}/versions/{versionId}/investment-curve?currency=BASE&indexType=ICC&basePeriod=2027-01");
            curve!.Points.Sum(p => p.PlannedMonthly).Should().Be(curve.BudgetDirectTotal);
            curve.PlannedAdjustedTotal.Should().BeGreaterThan(curve.ScheduledPlannedTotal);
            curve.CertifiedTotal.Should().BeGreaterThan(0m);
            curve.ActualPaidTotal.Should().Be(2_900_000.0000m);

            // =========================================================================
            // STEP 9: Download Shielded Client PDF, Professional PDF (ANX-05 CPM) & Live-Formula Excel (.xlsx)
            // =========================================================================
            var clientPdfBytes = await client.GetByteArrayAsync(
                $"/api/projects/{projectId}/versions/{versionId}/export/pdf-client");
            var clientPdfText = ExtractPdfText(clientPdfBytes);
            clientPdfText.Should().Contain(PublicIndirectLabel);
            clientPdfText.Should().NotContain(SecretBenefitLabel);
            clientPdfText.Should().NotContain(firstResource.ResourceCode);
            clientPdfText.Should().NotContain("Oficial Albañil E2E");
            clientPdfText.Should().NotContain("CRONOGRAMA CONSTRUCTIVO");

            var profPdfBytes = await client.GetByteArrayAsync(
                $"/api/projects/{projectId}/versions/{versionId}/export/pdf-professional");
            var profPdfText = ExtractPdfText(profPdfBytes);
            profPdfText.Should().Contain(SecretBenefitLabel);
            profPdfText.Should().Contain(firstResource.ResourceCode);
            profPdfText.Should().Contain("CRONOGRAMA CONSTRUCTIVO RESUMIDO");
            profPdfText.Should().Contain("[CRÍTICA]");
            profPdfText.Should().Contain("HOLG. RED.");

            var excelBytes = await client.GetByteArrayAsync(
                $"/api/projects/{projectId}/versions/{versionId}/export/excel");
            using var ms = new MemoryStream(excelBytes);
            using var wb = new XLWorkbook(ms);
            wb.Worksheets.Count.Should().Be(6);
            wb.Worksheet("01_Resumen").CellsUsed(c => c.HasFormula).Should().NotBeEmpty();
            wb.Worksheet("02_Presupuesto").CellsUsed(c => c.HasFormula).Should().NotBeEmpty();
            wb.Worksheet("03_APU").CellsUsed(c => c.HasFormula).Should().NotBeEmpty();

            var controlSheet = wb.Worksheet("06_Control_y_Curva");
            controlSheet.CellsUsed(c => c.GetString().Contains("CRONOGRAMA CONSTRUCTIVO", StringComparison.Ordinal))
                .Should().NotBeEmpty();
            controlSheet.CellsUsed(c => c.HasFormula && c.FormulaA1.StartsWith("SUM(H", StringComparison.Ordinal))
                .Should().NotBeEmpty();
            controlSheet.CellsUsed(c => c.HasFormula && c.FormulaA1.StartsWith("SUM(I", StringComparison.Ordinal))
                .Should().NotBeEmpty();
            controlSheet.CellsUsed(c => c.HasFormula && c.FormulaA1.StartsWith("SUM(J", StringComparison.Ordinal))
                .Should().NotBeEmpty();

            // Verify 0 formula errors and 100% grayscale across every worksheet
            foreach (var sheet in wb.Worksheets)
            {
                foreach (var cell in sheet.CellsUsed())
                {
                    if (cell.HasFormula)
                    {
                        cell.Value.IsError.Should().BeFalse($"Formula error in {sheet.Name}!{cell.Address}: {cell.FormulaA1}");
                    }

                    if (cell.Style.Fill.BackgroundColor.ColorType == XLColorType.Color)
                    {
                        var c = cell.Style.Fill.BackgroundColor.Color;
                        (c.R == c.G && c.G == c.B).Should().BeTrue($"Non-grayscale fill in {sheet.Name}!{cell.Address}");
                    }
                }
            }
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

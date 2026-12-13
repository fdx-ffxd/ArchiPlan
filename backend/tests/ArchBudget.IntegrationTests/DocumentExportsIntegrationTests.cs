using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Certificates;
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

public sealed class DocumentExportsIntegrationTests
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

    private static string ExtractAllPdfText(byte[] pdfBytes)
    {
        using var doc = PdfDocument.Open(pdfBytes);
        var sb = new StringBuilder();
        foreach (var page in doc.GetPages())
        {
            sb.AppendLine(page.Text);
        }
        return sb.ToString();
    }

    [Fact]
    public async Task AllFourDocumentaryDeliverables_PdfShieldingTriplicateAndExcelLiveFormulas()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();
            var token = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // 1. Create Project + Chapter + SubChapter + Item + APU (MAT + MO)
            var prjRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Vivienda Exportación Técnica", "Palermo, CABA", 220m, 45m, "Estudio Comitente SRL",
                    "30-71234567-9", "Av. Libertador 2200", "cliente@test.ar", 240, 30,
                    "30% anticipo, 70% certificados", "No incluye derechos", "Hormigón H30",
                    "ARS", "USD", []));
            prjRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var project = await prjRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var versionId = project.SelectedVersion.Id;

            var ch = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters",
                new CreateProjectChapterRequest("R01", "Estructura Resistente", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single();
            var sub = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters/{ch.Id}/subchapters",
                new CreateProjectSubChapterRequest("R01.01", "Hormigón Armado", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters.Single();
            var item = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{sub.Id}/items",
                new CreateProjectItemRequest("R01.01.001", "Losa Maciza H30", "m2", 100m, "Espesor 16cm", 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters[0].Items.Single();

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0001", "Material", "Hormigón Elaborado H30", "m3", "ARS", 10_000m, 0.2m, 5m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);
            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MO-0001", "Labor", "Oficial Armador", "hs", "ARS", 4_000m, 1.5m, 0m)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            // 2. Add internal secret indirect items + fee config
            const string SecretIndirectName1 = "Margen Interno Confidencial Beneficio";
            const string SecretIndirectName2 = "Estructura Operativa Secreta Estudio";
            const string PublicGlobalIndirectLabel = "Costos Indirectos, Gastos Generales y Gestión de Obra";

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/indirect-costs",
                new CreateIndirectCostItemRequest("IND-01", "BENEFICIO", SecretIndirectName1, "PERCENTAGE_OF_DIRECT", 15m, 1)))
                .StatusCode.Should().Be(HttpStatusCode.Created);
            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/indirect-costs",
                new CreateIndirectCostItemRequest("IND-02", "GASTOS_GENERALES", SecretIndirectName2, "FIXED_AMOUNT", 50_000m, 2)))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            (await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/professional-fees",
                new UpdateProfessionalFeeConfigRequest(
                    "PERCENTAGE", "DIRECT_PLUS_INDIRECT", 10m,
                    "PERCENTAGE_OF_FEES", 10m,
                    "PERCENTAGE_OF_FEES", 5m,
                    PublicGlobalIndirectLabel,
                    true)))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            // 3. Freeze version + create Gantt task + register Actual Expense + issue Certificate CERT-001
            (await client.PostAsync($"/api/projects/{projectId}/versions/{versionId}/freeze", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/gantt/autogenerate",
                new AutoGenerateGanttRequest(new DateOnly(2027, 1, 1), "CHAPTERS", 45)))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/actual-expenses",
                new CreateActualExpenseRequest(
                    versionId, item.Id, null, new DateOnly(2027, 1, 15), null, null, "FC-999",
                    40m, 350_000m, "ARS", 1_000m, "MATERIAL", "Hormigón parcial")))
                .StatusCode.Should().Be(HttpStatusCode.Created);

            var certRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/certificates",
                new CreateCertificateRequest(
                    versionId, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 1),
                    null, null, null, null, null, null, null, 5m, 0m, true, true, "Primer certificado",
                    [new CertificateLineInput(item.Id, 40m)]));
            certRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var cert = await certRes.Content.ReadFromJsonAsync<WorkCertificateDto>();
            (await client.PostAsync($"/api/projects/{projectId}/certificates/{cert!.Id}/issue", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            // =========================================================================
            // DELIVERABLE 1: PDF CLIENTE (STRICT SHIELDING VERIFICATION)
            // =========================================================================
            var clientPdfRes = await client.GetAsync($"/api/projects/{projectId}/versions/{versionId}/export/pdf-client");
            clientPdfRes.StatusCode.Should().Be(HttpStatusCode.OK);
            clientPdfRes.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
            clientPdfRes.Content.Headers.ContentDisposition!.FileName.Should().StartWith("ArchiPlan_");
            var clientPdfBytes = await clientPdfRes.Content.ReadAsByteArrayAsync();
            clientPdfBytes.Length.Should().BeGreaterThan(1_000);

            var clientPdfText = ExtractAllPdfText(clientPdfBytes);
            clientPdfText.Should().Contain("Losa Maciza H30");
            clientPdfText.Should().Contain(PublicGlobalIndirectLabel);
            // Shielded assertions: NO internal indirect labels, NO APU resource codes/names
            clientPdfText.Should().NotContain(SecretIndirectName1);
            clientPdfText.Should().NotContain(SecretIndirectName2);
            clientPdfText.Should().NotContain("MAT-0001");
            clientPdfText.Should().NotContain("MO-0001");
            clientPdfText.Should().NotContain("Oficial Armador");
            clientPdfText.Should().Contain("Presupuesto técnico sujeto a condiciones comerciales y vigencia indicada.");

            // =========================================================================
            // DELIVERABLE 2: PDF PROFESIONAL (FULL TECHNICAL ANNEXES)
            // =========================================================================
            var profPdfRes = await client.GetAsync($"/api/projects/{projectId}/versions/{versionId}/export/pdf-professional");
            profPdfRes.StatusCode.Should().Be(HttpStatusCode.OK);
            profPdfRes.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
            var profPdfBytes = await profPdfRes.Content.ReadAsByteArrayAsync();
            profPdfBytes.Length.Should().BeGreaterThan(2_000);

            var profPdfText = ExtractAllPdfText(profPdfBytes);
            profPdfText.Should().Contain("MAT-0001");
            profPdfText.Should().Contain("MO-0001");
            profPdfText.Should().Contain("Margen Interno Confidencial");
            profPdfText.Should().Contain(SecretIndirectName2);
            profPdfText.Should().Contain("ANX-04");
            profPdfText.Should().Contain("ANX-05");
            profPdfText.Should().Contain("Legajo técnico interno — Uso exclusivo del estudio de arquitectura y dirección de obra.");
            profPdfText.Should().Contain("100,00 %");
            profPdfText.Should().Contain("Mano de Obra");
            profPdfText.Should().Contain("Gastos Generales");
            profPdfText.Should().Contain("Beneficio");
            profPdfText.Should().Contain("USD");
            profPdfText.Should().NotContain("PERCENTAGE_OF_DIRECT");
            profPdfText.Should().NotContain("PERCENTAGE_OF_SUBTOTAL");
            profPdfText.Should().NotContain("PERCENTAGE_OF_FEES");
            profPdfText.Should().NotContain("GASTOS_GENERALES");
            profPdfText.Should().NotContain("SIN_EJECUCION");

            // =========================================================================
            // DELIVERABLE 3: PDF CERTIFICADO POR TRIPLICADO (ORIGINAL/DUPLICADO/TRIPLICADO)
            // =========================================================================
            var triPdfRes = await client.GetAsync($"/api/projects/{projectId}/certificates/{cert.Id}/export/pdf-triplicate");
            triPdfRes.StatusCode.Should().Be(HttpStatusCode.OK);
            triPdfRes.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
            var triPdfBytes = await triPdfRes.Content.ReadAsByteArrayAsync();
            triPdfBytes.Length.Should().BeGreaterThan(2_000);

            using (var triDoc = PdfDocument.Open(triPdfBytes))
            {
                triDoc.NumberOfPages.Should().BeGreaterThanOrEqualTo(3);
                var pageTexts = triDoc.GetPages().Select(p => p.Text).ToList();
                var fullTriText = string.Join("\n", pageTexts);
                fullTriText.Should().Contain("ORIGINAL");
                fullTriText.Should().Contain("DUPLICADO");
                fullTriText.Should().Contain("TRIPLICADO");
                fullTriText.Should().Contain("CERT-001");
                fullTriText.Should().Contain("Certificado de obra emitido conforme a medición verificada y contrato vigente.");
                fullTriText.Should().Contain("Factor 1,000000");
            }

            // =========================================================================
            // DELIVERABLE 4: EXCEL .XLSX WITH LIVE FORMULAS ACROSS ALL 6 SHEETS
            // =========================================================================
            var excelRes = await client.GetAsync($"/api/projects/{projectId}/versions/{versionId}/export/excel");
            excelRes.StatusCode.Should().Be(HttpStatusCode.OK);
            excelRes.Content.Headers.ContentType!.MediaType.Should().Be(
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            excelRes.Content.Headers.ContentDisposition!.FileName.Should().StartWith("ArchiPlan_");
            var excelBytes = await excelRes.Content.ReadAsByteArrayAsync();
            excelBytes.Length.Should().BeGreaterThan(2_000);

            using var excelStream = new MemoryStream(excelBytes);
            using var workbook = new XLWorkbook(excelStream);

            workbook.Worksheets.Select(w => w.Name).Should().ContainInOrder(
                "01_Resumen",
                "02_Presupuesto",
                "03_APU",
                "04_Explosion_Insumos",
                "05_Indirectos_Honorarios",
                "06_Control_y_Curva");

            // Verify real live Excel formulas (HasFormula == true) and print setup on EVERY sheet
            var forbiddenRawTokens = new[]
            {
                "PERCENTAGE_OF_DIRECT",
                "PERCENTAGE_OF_SUBTOTAL",
                "PERCENTAGE_OF_FEES",
                "GASTOS_GENERALES",
                "SIN_EJECUCION"
            };
            foreach (var sheetName in new[]
            {
                "01_Resumen",
                "02_Presupuesto",
                "03_APU",
                "04_Explosion_Insumos",
                "05_Indirectos_Honorarios",
                "06_Control_y_Curva"
            })
            {
                var ws = workbook.Worksheet(sheetName);
                var formulaCells = ws.CellsUsed(c => c.HasFormula).ToList();
                formulaCells.Should().NotBeEmpty($"la hoja {sheetName} debe contener fórmulas vivas de Excel");
                ws.PageSetup.PageOrientation.Should().Be(XLPageOrientation.Landscape);
                ws.PageSetup.PagesWide.Should().Be(1);

                foreach (var cell in ws.CellsUsed(c => !c.HasFormula))
                {
                    var text = cell.GetString();
                    foreach (var rawToken in forbiddenRawTokens)
                    {
                        text.Should().NotContain(rawToken);
                    }
                    text.Should().NotBe("Labor");
                }
            }

            // Verify live link from 06_Control_y_Curva to 02_Presupuesto
            var wsControl = workbook.Worksheet("06_Control_y_Curva");
            wsControl.CellsUsed(c => c.HasFormula && c.FormulaA1.Contains("'02_Presupuesto'!G", StringComparison.Ordinal))
                .Should().NotBeEmpty();

            // Verify cross-sheet formula links specifically
            var wsBudget = workbook.Worksheet("02_Presupuesto");
            wsBudget.CellsUsed(c => c.HasFormula && c.FormulaA1.Contains("'03_APU'!", StringComparison.Ordinal))
                .Should().NotBeEmpty();
            wsBudget.CellsUsed(c => c.HasFormula && c.FormulaA1.Contains("SUM(", StringComparison.Ordinal))
                .Should().NotBeEmpty();

            var wsSummary = workbook.Worksheet("01_Resumen");
            wsSummary.CellsUsed(c => c.HasFormula && c.FormulaA1.Contains("'02_Presupuesto'!", StringComparison.Ordinal))
                .Should().NotBeEmpty();
            wsSummary.CellsUsed(c => c.HasFormula && c.FormulaA1.Contains("'05_Indirectos_Honorarios'!", StringComparison.Ordinal))
                .Should().NotBeEmpty();
            wsSummary.CellsUsed(c => c.HasFormula && c.FormulaA1.Contains("SUM(", StringComparison.Ordinal))
                .Should().NotBeEmpty();

            AssertWorkbookHasNoFormulaErrorsAndPureGrayscale(workbook);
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

    [Fact]
    public async Task EmptyEdgeCases_NoLogoZeroIndirectsZeroExpensesZeroGantt_AndUnsafeSvgLogoRejection()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();
            var token = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // 1. Reject unsafe SVG logo containing onload event handler (XSS protection)
            using var badSvgForm = new MultipartFormDataContent();
            using var badSvgContent = new ByteArrayContent(
                Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"><rect width=\"10\" height=\"10\"/></svg>"));
            badSvgContent.Headers.ContentType = new MediaTypeHeaderValue("image/svg+xml");
            badSvgForm.Add(badSvgContent, "file", "evil.svg");
            var badSvgRes = await client.PostAsync("/api/studio/profile/logo", badSvgForm);
            badSvgRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // 2. Create minimal project with NO logo, 0 indirects, 0 actual expenses, 0 Gantt tasks
            var prjRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Obra Mínima Sin Logo", "Córdoba", 100m, 0m, "Comitente Mínimo",
                    null, null, null, 90, 15, null, null, null, "ARS", "USD", []));
            prjRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var project = await prjRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var versionId = project.SelectedVersion.Id;

            var ch = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters",
                new CreateProjectChapterRequest("R01", "Preliminares", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single();
            var sub = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters/{ch.Id}/subchapters",
                new CreateProjectSubChapterRequest("R01.01", "Replanteo", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters.Single();
            var item = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{sub.Id}/items",
                new CreateProjectItemRequest("R01.01.001", "Trazado", "gl", 1m, "", 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters[0].Items.Single();

            // Freeze & issue minimal certificate
            (await client.PostAsync($"/api/projects/{projectId}/versions/{versionId}/freeze", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);
            var certRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/certificates",
                new CreateCertificateRequest(
                    versionId, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 1),
                    null, null, null, null, null, null, null, 0m, 0m, false, false, null,
                    [new CertificateLineInput(item.Id, 1m)]));
            certRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var cert = await certRes.Content.ReadFromJsonAsync<WorkCertificateDto>();

            // All 4 deliverables MUST succeed cleanly without NullReferenceException or DivideByZeroException
            var pdfCli = await client.GetAsync($"/api/projects/{projectId}/versions/{versionId}/export/pdf-client");
            pdfCli.StatusCode.Should().Be(HttpStatusCode.OK);
            (await pdfCli.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(500);

            var pdfPro = await client.GetAsync($"/api/projects/{projectId}/versions/{versionId}/export/pdf-professional");
            pdfPro.StatusCode.Should().Be(HttpStatusCode.OK);
            (await pdfPro.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(500);

            var pdfTri = await client.GetAsync($"/api/projects/{projectId}/certificates/{cert!.Id}/export/pdf-triplicate");
            pdfTri.StatusCode.Should().Be(HttpStatusCode.OK);
            (await pdfTri.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(500);

            var xlsxRes = await client.GetAsync($"/api/projects/{projectId}/versions/{versionId}/export/excel");
            xlsxRes.StatusCode.Should().Be(HttpStatusCode.OK);
            using var ms = new MemoryStream(await xlsxRes.Content.ReadAsByteArrayAsync());
            using var wb = new XLWorkbook(ms);
            AssertWorkbookHasNoFormulaErrorsAndPureGrayscale(wb);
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

    private static void AssertWorkbookHasNoFormulaErrorsAndPureGrayscale(XLWorkbook workbook)
    {
        foreach (var ws in workbook.Worksheets)
        {
            foreach (var cell in ws.CellsUsed())
            {
                if (cell.HasFormula)
                {
                    var evaluated = cell.Value;
                    evaluated.IsError.Should().BeFalse(
                        $"la celda {ws.Name}!{cell.Address} con fórmula '{cell.FormulaA1}' evaluó con error: {evaluated}");
                }

                var fillColor = cell.Style.Fill.BackgroundColor;
                if (fillColor.ColorType == XLColorType.Color)
                {
                    var c = fillColor.Color;
                    (c.R == c.G && c.G == c.B).Should().BeTrue(
                        $"la celda {ws.Name}!{cell.Address} tiene color de relleno fuera de escala de grises: #{c.R:X2}{c.G:X2}{c.B:X2}");
                }

                var fontColor = cell.Style.Font.FontColor;
                if (fontColor.ColorType == XLColorType.Color)
                {
                    var c = fontColor.Color;
                    (c.R == c.G && c.G == c.B).Should().BeTrue(
                        $"la celda {ws.Name}!{cell.Address} tiene color de fuente fuera de escala de grises: #{c.R:X2}{c.G:X2}{c.B:X2}");
                }
            }
        }
    }

    [Fact]
    public async Task AdminExport_ResolvesOwningStudioProfileLetterhead()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var proClient = factory.CreateClient();
            var proToken = await LoginAsync(proClient, "arquitecto@archiplan.local", "Arqui1234!");
            proClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", proToken);

            var prjRes = await proClient.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Obra Membrete Admin", "Rosario", 100m, 0m, "Comitente SA",
                    null, null, null, 90, 15, "Contado", "Ninguna", "Ninguna", "ARS", "USD", []));
            prjRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var project = await prjRes.Content.ReadFromJsonAsync<ProjectDetailDto>();

            using var adminClient = factory.CreateClient();
            var adminToken = await LoginAsync(adminClient, "admin@archiplan.local", "Admin1234!");
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

            var pdfRes = await adminClient.GetAsync(
                $"/api/projects/{project!.Id}/versions/{project.SelectedVersion.Id}/export/pdf-client");
            pdfRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var pdfText = ExtractAllPdfText(await pdfRes.Content.ReadAsByteArrayAsync());
            pdfText.Should().Contain("Estudio Base de Arquitectura");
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

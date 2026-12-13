using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Certificates;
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

public sealed class WorkCertificatesIntegrationTests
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
    public async Task CertificateLifecycle_CreateEditIssueVerifyImmutabilityTriplicateAndVoid()
    {
        var (factory, sqlite) = await CreateFactoryAsync();
        try
        {
            using var client = factory.CreateClient();
            var token = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // 1. Create project + item (100 m2 @ 10,000 = 1,000,000 ARS)
            var prjRes = await client.PostAsJsonAsync(
                "/api/projects",
                new CreateProjectRequest(
                    "Edificio Certificación", "Belgrano", 300m, 40m, "Comitente Cert",
                    "30-70000000-1", null, null, 360, 30, null, null, null, "ARS", "USD", []));
            var project = await prjRes.Content.ReadFromJsonAsync<ProjectDetailDto>();
            var projectId = project!.Id;
            var versionId = project.SelectedVersion.Id;

            var ch = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters",
                new CreateProjectChapterRequest("R01", "Estructura", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single();
            var sub = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/chapters/{ch.Id}/subchapters",
                new CreateProjectSubChapterRequest("R01.01", "Hormigón", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters.Single();
            var item = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/subchapters/{sub.Id}/items",
                new CreateProjectItemRequest("R01.01.001", "Losa H°A°", "m2", 100m, "H30", 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters[0].Items.Single();
            await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{versionId}/items/{item.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0001", "Material", "Hormigón H30", "m3", "ARS", 10_000m, 1m, 0m));

            // 2. Reject creating certificate on BORRADOR version
            var rejectDraftRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/certificates",
                new CreateCertificateRequest(
                    versionId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 2),
                    null, null, null, null, null, null, null, 5m, 0m, true, true, null,
                    [new CertificateLineInput(item.Id, 20m)]));
            rejectDraftRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // 3. Freeze v1 -> now certifiable
            var freezeRes = await client.PostAsync($"/api/projects/{projectId}/versions/{versionId}/freeze", null);
            freezeRes.StatusCode.Should().Be(HttpStatusCode.OK);

            var createCert1Res = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/certificates",
                new CreateCertificateRequest(
                    versionId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 2),
                    null, null, null, null, null, null, null, 5m, 0m, true, true, "Primer avance",
                    [new CertificateLineInput(item.Id, 30m)]));
            createCert1Res.StatusCode.Should().Be(HttpStatusCode.Created);
            var cert1 = await createCert1Res.Content.ReadFromJsonAsync<WorkCertificateDto>();
            cert1!.CertificateNumber.Should().Be("CERT-001");
            cert1.Status.Should().Be("BORRADOR");
            cert1.DirectCurrentPeriodAmount.Should().Be(300_000.0000m);

            // 4. Edit draft lines (30 -> 40 m2)
            var editCert1Res = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/certificates/{cert1.Id}",
                new UpdateCertificateRequest(
                    new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 2),
                    null, null, null, null, null, null, null, 5m, 0m, true, true, "Ajuste borrador",
                    [new CertificateLineInput(item.Id, 40m)]));
            editCert1Res.StatusCode.Should().Be(HttpStatusCode.OK);
            var editedCert1 = await editCert1Res.Content.ReadFromJsonAsync<WorkCertificateDto>();
            editedCert1!.DirectCurrentPeriodAmount.Should().Be(400_000.0000m);
            editedCert1.RetentionFundAmount.Should().Be(20_000.0000m);
            editedCert1.NetPayablePrimary.Should().Be(380_000.0000m);

            // 5. Issue CERT-001 -> immutable (PUT returns 409 Conflict)
            var issueRes = await client.PostAsync($"/api/projects/{projectId}/certificates/{cert1.Id}/issue", null);
            issueRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var issued = await issueRes.Content.ReadFromJsonAsync<WorkCertificateDto>();
            issued!.Status.Should().Be("EMITIDO");
            issued.FrozenHashSha256.Should().NotBeNullOrWhiteSpace();

            var blockedEditRes = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/certificates/{cert1.Id}",
                new UpdateCertificateRequest(
                    new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 2),
                    null, null, null, null, null, null, null, 5m, 0m, true, true, "Intento ilegal",
                    [new CertificateLineInput(item.Id, 45m)]));
            blockedEditRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

            // 6. Verify Triplicate Payload has ORIGINAL, DUPLICADO, TRIPLICADO + 3 signature blocks
            var triplicate = await client.GetFromJsonAsync<CertificateTriplicatePayloadDto>(
                $"/api/projects/{projectId}/certificates/{cert1.Id}/triplicate-payload");
            triplicate.Should().NotBeNull();
            triplicate!.Copies.Select(c => c.CopyLabel).Should().Equal("ORIGINAL", "DUPLICADO", "TRIPLICADO");
            triplicate.Copies.All(c => c.SignatureBlocks.Count == 3).Should().BeTrue();

            // 7. Verify CERT-002 cannot exceed remaining 60 m2
            var overLimitRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/certificates",
                new CreateCertificateRequest(
                    versionId, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 2),
                    null, null, null, null, null, null, null, 0m, 0m, true, true, null,
                    [new CertificateLineInput(item.Id, 65m)]));
            overLimitRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            // 8. Void CERT-001 -> releases 40 m2 so full 100 m2 is available again
            var voidRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/certificates/{cert1.Id}/void",
                new VoidCertificateRequest("Error de medición"));
            voidRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var voided = await voidRes.Content.ReadFromJsonAsync<WorkCertificateDto>();
            voided!.Status.Should().Be("ANULADO");

            var availabilityAfterVoid = await client.GetFromJsonAsync<List<CertifiableItemAvailabilityDto>>(
                $"/api/projects/{projectId}/versions/{versionId}/certifiable-items");
            availabilityAfterVoid!.Single().RemainingQuantity.Should().Be(100.0000m);

            // 9. Create an ADICIONAL version, add an extra item, freeze it, and certify both base + additional
            var addVerRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/additional",
                new CreateAdditionalVersionRequest(versionId, null));
            addVerRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var addVer = await addVerRes.Content.ReadFromJsonAsync<BudgetVersionDetailDto>();
            var addVerId = addVer!.Id;

            var addCh = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{addVerId}/chapters",
                new CreateProjectChapterRequest("R90", "Adicional Obra", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters.Single();
            var addSub = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{addVerId}/chapters/{addCh.Id}/subchapters",
                new CreateProjectSubChapterRequest("R90.01", "Ampliación", null, 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters.Single();
            var addItem = (await (await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{addVerId}/subchapters/{addSub.Id}/items",
                new CreateProjectItemRequest("R90.01.001", "Pérgola Metálica", "m2", 20m, "Adicional", 1)))
                .Content.ReadFromJsonAsync<CalculatedBudgetTreeDto>())!.Chapters[0].SubChapters[0].Items.Single();
            await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/versions/{addVerId}/items/{addItem.Id}/resources",
                new CreateProjectItemResourceRequest(null, "MAT-0090", "Material", "Perfil IPN", "kg", "ARS", 20_000m, 1m, 0m));

            (await client.PostAsync($"/api/projects/{projectId}/versions/{addVerId}/freeze", null))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            var certifiableWithAdditional = await client.GetFromJsonAsync<List<CertifiableItemAvailabilityDto>>(
                $"/api/projects/{projectId}/versions/{versionId}/certifiable-items");
            certifiableWithAdditional.Should().HaveCount(2);
            certifiableWithAdditional!.Select(c => c.ProjectItemId).Should().Contain([item.Id, addItem.Id]);

            var certWithAddRes = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/certificates",
                new CreateCertificateRequest(
                    versionId, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 1),
                    null, null, null, null, null, null, null, 0m, 0m, false, false, "Base + Adicional",
                    [new CertificateLineInput(item.Id, 20m), new CertificateLineInput(addItem.Id, 10m)]));
            certWithAddRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var certWithAdd = await certWithAddRes.Content.ReadFromJsonAsync<WorkCertificateDto>();
            certWithAdd!.Lines.Should().HaveCount(2);
            certWithAdd.DirectCurrentPeriodAmount.Should().Be(400_000.0000m); // 20*10k + 10*20k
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

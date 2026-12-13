using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ArchBudget.Application.Admin;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Infrastructure.Persistence;
using ArchBudget.Infrastructure.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace ArchBudget.IntegrationTests;

public sealed class AuthAndAdminIntegrationTests
{
    private sealed class FixedTenantContext(Guid? tenantId, bool isPlatformAdmin) : ITenantContext
    {
        public Guid? TenantId => tenantId;
        public Guid? UserId => null;
        public string? UserEmail => null;
        public bool IsPlatformAdmin => isPlatformAdmin;
    }

    private static async Task<(WebApplicationFactory<Program> Factory, SqliteConnection? SqliteConnection)> CreateSeededFactoryAsync()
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

    private static async Task<AuthTokenResponse> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<AuthTokenResponse>();
        payload.Should().NotBeNull();
        return payload!;
    }

    [Fact]
    public async Task Login_Refresh_Me_And_Logout_WorkEndToEndAndRejectInvalidCredentials()
    {
        var (factory, sqlite) = await CreateSeededFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var failedResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("arquitecto@archiplan.local", "ClaveErronea999!"));
        failedResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var session = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
        session.User.Role.Should().Be("Professional");
        session.User.TenantCode.Should().Be("EST-001");

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        var meResponse = await client.SendAsync(meRequest);
        meResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var meUser = await meResponse.Content.ReadFromJsonAsync<AuthUserDto>();
        meUser!.Email.Should().Be("arquitecto@archiplan.local");

        var refreshResponse = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(session.RefreshToken));
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = await refreshResponse.Content.ReadFromJsonAsync<AuthTokenResponse>();
        rotated!.RefreshToken.Should().NotBe(session.RefreshToken);

        var replayResponse = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(session.RefreshToken));
        replayResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var logoutResponse = await client.PostAsJsonAsync(
            "/api/auth/logout",
            new LogoutRequest(rotated.RefreshToken));
        logoutResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterLogoutRefresh = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(rotated.RefreshToken));
        afterLogoutRefresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoints_WhenCalledByProfessional_Return403Forbidden()
    {
        var (factory, sqlite) = await CreateSeededFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var session = await LoginAsync(client, "arquitecto@archiplan.local", "Arqui1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);

        var tenantsResponse = await client.GetAsync(new Uri("/api/admin/tenants", UriKind.Relative));
        var createTenantResponse = await client.PostAsJsonAsync(
            "/api/admin/tenants",
            new CreateTenantRequest("EST-999", "Intento No Autorizado", null));
        var usersResponse = await client.GetAsync(new Uri("/api/admin/users", UriKind.Relative));
        var auditResponse = await client.GetAsync(new Uri("/api/admin/audit-logs", UriKind.Relative));

        tenantsResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        createTenantResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        usersResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        auditResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdminEndpoints_WhenCalledByAdmin_ManageTenantsUsersAndAuditLogs()
    {
        var (factory, sqlite) = await CreateSeededFactoryAsync();
        await using var _ = factory;
        using var __ = sqlite;
        using var client = factory.CreateClient();

        var adminSession = await LoginAsync(client, "admin@archiplan.local", "Admin1234!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminSession.AccessToken);

        var createTenantResponse = await client.PostAsJsonAsync(
            "/api/admin/tenants",
            new CreateTenantRequest("EST-002", "Estudio Norte", "30-11223344-5"));
        createTenantResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdTenant = await createTenantResponse.Content.ReadFromJsonAsync<TenantDto>();
        createdTenant!.Code.Should().Be("EST-002");

        var createUserResponse = await client.PostAsJsonAsync(
            "/api/admin/users",
            new CreateUserRequest(
                "socio@estudionorte.com",
                "Arq. Laura Gómez",
                "Norte2026!",
                "Professional",
                createdTenant.Id));
        createUserResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdUser = await createUserResponse.Content.ReadFromJsonAsync<AdminUserDto>();
        createdUser!.TenantId.Should().Be(createdTenant.Id);

        var suspendResponse = await client.PatchAsJsonAsync(
            $"/api/admin/users/{createdUser.Id}/status",
            new SetActiveStatusRequest(false));
        suspendResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var suspendedUser = await suspendResponse.Content.ReadFromJsonAsync<AdminUserDto>();
        suspendedUser!.IsActive.Should().BeFalse();

        var suspendedLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("socio@estudionorte.com", "Norte2026!"));
        suspendedLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var auditResponse = await client.GetAsync(
            new Uri("/api/admin/audit-logs?userEmail=admin@archiplan.local", UriKind.Relative));
        auditResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var logs = await auditResponse.Content.ReadFromJsonAsync<List<AuditLogDto>>();
        logs.Should().NotBeNull();
        logs!.Should().Contain(x => x.Action == "TENANT_CREATED");
        logs.Should().Contain(x => x.Action == "USER_CREATED");
        logs.Should().Contain(x => x.Action == "USER_STATUS_CHANGED");
    }

    [Fact]
    public async Task GlobalTenantQueryFilter_StrictlyIsolatesDataPerTenantId()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ArchBudgetDbContext>()
            .UseSqlite(connection)
            .Options;

        var nowUtc = DateTimeOffset.UtcNow;
        var hasher = new Pbkdf2PasswordHasher();
        var tenantA = Tenant.Create("EST-A01", "Estudio A", null, nowUtc);
        var tenantB = Tenant.Create("EST-B01", "Estudio B", null, nowUtc);

        await using (var setupContext = new ArchBudgetDbContext(options, new FixedTenantContext(null, isPlatformAdmin: true)))
        {
            await setupContext.Database.EnsureCreatedAsync();
            setupContext.Tenants.AddRange(tenantA, tenantB);
            setupContext.Users.AddRange(
                User.Create("a@estudioa.com", "Usuario A", hasher.Hash("ClaveA1234!"), UserRole.Professional, tenantA.Id, nowUtc),
                User.Create("b@estudiob.com", "Usuario B", hasher.Hash("ClaveB1234!"), UserRole.Professional, tenantB.Id, nowUtc),
                User.Create("root@archiplan.local", "Admin Global", hasher.Hash("ClaveRoot1234!"), UserRole.Admin, null, nowUtc));
            setupContext.AuditLogs.AddRange(
                AuditLog.Create(tenantA.Id, null, "a@estudioa.com", "TENANT_A_ACTION", "Project", "1", null, nowUtc),
                AuditLog.Create(tenantB.Id, null, "b@estudiob.com", "TENANT_B_ACTION", "Project", "2", null, nowUtc));
            await setupContext.SaveChangesAsync();
        }

        await using (var contextA = new ArchBudgetDbContext(options, new FixedTenantContext(tenantA.Id, isPlatformAdmin: false)))
        {
            var usersA = await contextA.Users.ToListAsync();
            var logsA = await contextA.AuditLogs.ToListAsync();

            usersA.Should().ContainSingle().Which.Email.Should().Be("a@estudioa.com");
            logsA.Should().ContainSingle().Which.Action.Should().Be("TENANT_A_ACTION");
        }

        await using (var contextB = new ArchBudgetDbContext(options, new FixedTenantContext(tenantB.Id, isPlatformAdmin: false)))
        {
            var usersB = await contextB.Users.ToListAsync();
            var logsB = await contextB.AuditLogs.ToListAsync();

            usersB.Should().ContainSingle().Which.Email.Should().Be("b@estudiob.com");
            logsB.Should().ContainSingle().Which.Action.Should().Be("TENANT_B_ACTION");
        }

        await using (var anonymousContext = new ArchBudgetDbContext(options, AnonymousTenantContext.Instance))
        {
            (await anonymousContext.Users.CountAsync()).Should().Be(0);
            (await anonymousContext.AuditLogs.CountAsync()).Should().Be(0);
        }

        await using (var adminContext = new ArchBudgetDbContext(options, new FixedTenantContext(null, isPlatformAdmin: true)))
        {
            (await adminContext.Users.CountAsync()).Should().Be(3);
            (await adminContext.AuditLogs.CountAsync()).Should().Be(2);
        }
    }
}

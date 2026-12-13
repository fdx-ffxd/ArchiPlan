using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ArchBudget.Application.Auth;
using ArchBudget.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace ArchBudget.IntegrationTests;

public sealed class SecurityHardeningIntegrationTests
{
    private static async Task<(WebApplicationFactory<Program> Factory, SqliteConnection? Sqlite)> CreateHardenedFactoryAsync(
        Dictionary<string, string?>? extraConfig = null)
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
                if (extraConfig is not null)
                {
                    builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(extraConfig));
                }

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

    [Fact]
    public async Task SecurityHeaders_Cors_PayloadSizeLimits_AndProblemDetailsAreEnforced()
    {
        var (factory, sqlite) = await CreateHardenedFactoryAsync(new Dictionary<string, string?>
        {
            ["Cors:AllowedOriginsCsv"] = "https://app.archiplan.com"
        });

        try
        {
            using var client = factory.CreateClient();

            // 1. Security Headers + CORS allowed origin
            using var allowedReq = new HttpRequestMessage(HttpMethod.Get, "/api/health");
            allowedReq.Headers.Add("Origin", "https://app.archiplan.com");
            var allowedRes = await client.SendAsync(allowedReq);
            allowedRes.StatusCode.Should().Be(HttpStatusCode.OK);
            allowedRes.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
            allowedRes.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");
            allowedRes.Headers.GetValues("Referrer-Policy").Should().Contain("strict-origin-when-cross-origin");
            allowedRes.Headers.GetValues("Access-Control-Allow-Origin").Should().Contain("https://app.archiplan.com");

            // 2. CORS rejects unconfigured origin
            using var blockedReq = new HttpRequestMessage(HttpMethod.Get, "/api/health");
            blockedReq.Headers.Add("Origin", "https://evil.example.net");
            var blockedRes = await client.SendAsync(blockedReq);
            blockedRes.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();

            // 3. Oversized JSON import (> 5 MB) returns 413 RFC 7807 ProblemDetails
            var loginRes = await client.PostAsJsonAsync(
                "/api/auth/login",
                new LoginRequest("arquitecto@archiplan.local", "Arqui1234!"));
            var token = (await loginRes.Content.ReadFromJsonAsync<AuthTokenResponse>())!.AccessToken;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var oversizedPayload = new string('a', (5 * 1024 * 1024) + 1024);
            using var largeContent = new StringContent(oversizedPayload, Encoding.UTF8, "application/json");
            var largeRes = await client.PostAsync("/api/catalog/import/json", largeContent);
            largeRes.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
            largeRes.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
            var largeBody = await largeRes.Content.ReadAsStringAsync();
            largeBody.Should().NotContain("StackTrace");

            // 4. Malformed JSON returns 400 ProblemDetails without leaking stack trace
            using var badJson = new StringContent("{ invalid json", Encoding.UTF8, "application/json");
            var badRes = await client.PostAsync("/api/projects", badJson);
            badRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var badBody = await badRes.Content.ReadAsStringAsync();
            badBody.Should().NotContain("System.Text.Json");
            badBody.Should().NotContain("StackTrace");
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
    public async Task LoginEndpoint_EnforcesRateLimitingWith429ProblemDetails()
    {
        var (factory, sqlite) = await CreateHardenedFactoryAsync(new Dictionary<string, string?>
        {
            ["RateLimiting:LoginPermitLimit"] = "3",
            ["RateLimiting:LoginWindowSeconds"] = "60"
        });

        try
        {
            using var client = factory.CreateClient();
            var badLogin = new LoginRequest("arquitecto@archiplan.local", "WrongPassword!");

            for (var i = 0; i < 3; i++)
            {
                var res = await client.PostAsJsonAsync("/api/auth/login", badLogin);
                res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            }

            // 4th attempt within the same window MUST return 429 Too Many Requests
            var throttled = await client.PostAsJsonAsync("/api/auth/login", badLogin);
            throttled.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            throttled.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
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
    public async Task SpoofedXForwardedFor_DoesNotBypassRateLimit_AndRefreshIsRateLimited()
    {
        var (factory, sqlite) = await CreateHardenedFactoryAsync(new Dictionary<string, string?>
        {
            ["RateLimiting:LoginPermitLimit"] = "2",
            ["RateLimiting:LoginWindowSeconds"] = "60",
            ["RateLimiting:SessionPermitLimit"] = "2",
            ["RateLimiting:SessionWindowSeconds"] = "60"
        });

        try
        {
            using var client = factory.CreateClient();
            var badLogin = new LoginRequest("arquitecto@archiplan.local", "WrongPassword!");

            for (var i = 0; i < 2; i++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
                {
                    Content = JsonContent.Create(badLogin)
                };
                req.Headers.Add("X-Forwarded-For", $"203.0.113.{10 + i}");
                var res = await client.SendAsync(req);
                res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            }

            // Different spoofed X-Forwarded-For MUST still hit 429 for untrusted client
            using var spoofedReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(badLogin)
            };
            spoofedReq.Headers.Add("X-Forwarded-For", "198.51.100.99");
            var throttledLogin = await client.SendAsync(spoofedReq);
            throttledLogin.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

            // /api/auth/refresh also enforces rate limiting
            var badRefresh = new RefreshRequest("invalid-refresh-token");
            for (var i = 0; i < 2; i++)
            {
                var res = await client.PostAsJsonAsync("/api/auth/refresh", badRefresh);
                res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            }

            var throttledRefresh = await client.PostAsJsonAsync("/api/auth/refresh", badRefresh);
            throttledRefresh.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            throttledRefresh.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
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
    public void ProductionStartup_WithDevSecrets_ThrowsInvalidOperationException()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.ConfigureAppConfiguration((_, cfg) =>
                {
                    cfg.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Jwt:SigningKey"] = "ARCHIPLAN_DEV_SIGNING_KEY_MINIMUM_32_BYTES_LENGTH_2026!",
                        ["Seed:Enabled"] = "true",
                        ["Seed:AdminPassword"] = "Admin1234!",
                        ["Seed:ProfessionalPassword"] = "Arqui1234!"
                    });
                });
            });

        Action act = () => factory.CreateClient();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Producción*");
    }
}

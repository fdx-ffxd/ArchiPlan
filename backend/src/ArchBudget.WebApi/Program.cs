using ArchBudget.Application.Common;
using ArchBudget.Application.Health;
using ArchBudget.Domain.Entities;
using ArchBudget.Infrastructure;
using ArchBudget.Infrastructure.Persistence;
using ArchBudget.Infrastructure.Persistence.Seeding;
using ArchBudget.Infrastructure.Security;
using ArchBudget.WebApi.Endpoints;
using ArchBudget.WebApi.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

SecurityHardeningExtensions.ValidateProductionSecrets(builder.Configuration, builder.Environment);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = SecurityHardeningExtensions.MaxGlobalRequestBodyBytes;
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSaasSecurityHardening();

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = JwtTokenService.CreateTokenValidationParameters(jwtOptions);
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", policy => policy.RequireRole(nameof(UserRole.Admin)));

var app = builder.Build();

if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ArchBudgetDbContext>();
    if (dbContext.Database.IsRelational())
    {
        await dbContext.Database.MigrateAsync().ConfigureAwait(false);
    }

    var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
    await seeder.SeedAsync(CancellationToken.None).ConfigureAwait(false);
}

app.UseForwardedHeaders();
app.UseGlobalProblemDetailsExceptionHandler(app.Environment);
app.UseSecurityHeaders();
app.UsePayloadSizeValidation();
app.UseCors(SecurityHardeningExtensions.CorsPolicyName);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", async (HealthCheckService healthCheckService, CancellationToken cancellationToken) =>
{
    var result = await healthCheckService.CheckAsync(cancellationToken).ConfigureAwait(false);
    return string.Equals(result.Status, "healthy", StringComparison.Ordinal)
        ? Results.Ok(result)
        : Results.Json(result, statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

app.MapAuthEndpoints();
app.MapAdminEndpoints();
app.MapCatalogEndpoints();
app.MapStudioEndpoints();
app.MapProjectEndpoints();
app.MapBudgetEndpoints();
app.MapEconomicsEndpoints();
app.MapFinancialsEndpoints();
app.MapProcurementEndpoints();
app.MapExecutionEndpoints();
app.MapCertificateEndpoints();
app.MapPlanningEndpoints();
app.MapExportEndpoints();

app.Run();

public partial class Program;

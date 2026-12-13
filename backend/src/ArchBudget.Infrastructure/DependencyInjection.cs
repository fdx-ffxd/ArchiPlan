using ArchBudget.Application.Admin;
using ArchBudget.Application.Auth;
using ArchBudget.Application.Budget;
using ArchBudget.Application.Catalog;
using ArchBudget.Application.Certificates;
using ArchBudget.Application.Economics;
using ArchBudget.Application.Execution;
using ArchBudget.Application.Exports;
using ArchBudget.Application.Financials;
using ArchBudget.Application.Health;
using ArchBudget.Application.Planning;
using ArchBudget.Application.Procurement;
using ArchBudget.Application.Projects;
using ArchBudget.Infrastructure.Exports;
using ArchBudget.Infrastructure.Persistence;
using ArchBudget.Infrastructure.Persistence.Repositories;
using ArchBudget.Infrastructure.Persistence.Seeding;
using ArchBudget.Infrastructure.Security;
using ArchBudget.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ArchBudget.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "No se encontró la cadena de conexión 'DefaultConnection' en la configuración.");

        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        var seedOptions = configuration.GetSection(SeedOptions.SectionName).Get<SeedOptions>() ?? new SeedOptions();

        services.AddSingleton(jwtOptions);
        services.AddSingleton(seedOptions);

        services.AddDbContext<ArchBudgetDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        services.AddScoped<IDatabaseHealthChecker, DatabaseHealthChecker>();
        services.AddScoped<HealthCheckService>();

        services.AddScoped<IAuthRepository, AuthRepository>();
        services.AddScoped<AuthService>();

        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<AdminService>();

        services.AddScoped<ICatalogRepository, CatalogRepository>();
        services.AddScoped<CatalogService>();
        services.AddScoped<CatalogImportExportService>();

        services.AddSingleton<IStudioLogoStorage>(_ =>
            new LocalStudioLogoStorage(configuration["Storage:StudioLogosPath"]));
        services.AddScoped<IStudioProfileRepository, StudioProfileRepository>();
        services.AddScoped<StudioProfileService>();

        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<ProjectService>();
        services.AddScoped<BudgetTreeService>();
        services.AddScoped<FinancialsService>();

        services.AddScoped<IEconomicsRepository, EconomicsRepository>();
        services.AddScoped<EconomicsService>();
        services.AddScoped<EconomicTransferService>();

        services.AddScoped<ISupplierRepository, SupplierRepository>();
        services.AddScoped<ResourceExplosionService>();
        services.AddScoped<SupplierService>();

        services.AddScoped<IActualExpenseRepository, ActualExpenseRepository>();
        services.AddScoped<ActualExecutionService>();

        services.AddScoped<ICertificateRepository, CertificateRepository>();
        services.AddScoped<CertificateService>();

        services.AddScoped<IScheduleRepository, ScheduleRepository>();
        services.AddScoped<PlanningService>();

        services.AddSingleton<IDocumentExportGenerator, DocumentExportGenerator>();
        services.AddScoped<ExportService>();

        services.AddScoped<CatalogPresetSeeder>();
        services.AddScoped<EconomicDataSeeder>();
        services.AddScoped<DatabaseSeeder>();

        return services;
    }
}

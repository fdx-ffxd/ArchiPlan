using ArchBudget.Application.Auth;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Seeding;

public sealed class DatabaseSeeder(
    ArchBudgetDbContext dbContext,
    IPasswordHasher passwordHasher,
    CatalogPresetSeeder catalogPresetSeeder,
    EconomicDataSeeder economicDataSeeder,
    SeedOptions options)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (!options.Enabled)
        {
            return;
        }

        await SeedAuthAndTenantsAsync(cancellationToken).ConfigureAwait(false);
        await catalogPresetSeeder.SeedAsync(cancellationToken).ConfigureAwait(false);
        await economicDataSeeder.SeedAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task SeedAuthAndTenantsAsync(CancellationToken cancellationToken)
    {

        var nowUtc = DateTimeOffset.UtcNow;

        var adminEmail = options.AdminEmail.Trim().ToLowerInvariant();
        var adminExists = await dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(x => x.Email == adminEmail, cancellationToken)
            .ConfigureAwait(false);

        if (!adminExists)
        {
            var admin = User.Create(
                adminEmail,
                options.AdminFullName,
                passwordHasher.Hash(options.AdminPassword),
                UserRole.Admin,
                tenantId: null,
                createdAtUtc: nowUtc);

            await dbContext.Users.AddAsync(admin, cancellationToken).ConfigureAwait(false);
            await dbContext.AuditLogs.AddAsync(
                AuditLog.Create(
                    null,
                    admin.Id,
                    admin.Email,
                    "SEED_ADMIN_CREATED",
                    nameof(User),
                    admin.Id.ToString(),
                    "Alta inicial de administrador vía seeder.",
                    nowUtc),
                cancellationToken).ConfigureAwait(false);
        }

        var tenantCode = options.DefaultTenantCode.Trim().ToUpperInvariant();
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(x => x.Code == tenantCode, cancellationToken)
            .ConfigureAwait(false);

        if (tenant is null)
        {
            tenant = Tenant.Create(tenantCode, options.DefaultTenantName, options.DefaultTenantTaxId, nowUtc);
            await dbContext.Tenants.AddAsync(tenant, cancellationToken).ConfigureAwait(false);
            await dbContext.AuditLogs.AddAsync(
                AuditLog.Create(
                    tenant.Id,
                    null,
                    adminEmail,
                    "SEED_TENANT_CREATED",
                    nameof(Tenant),
                    tenant.Id.ToString(),
                    $"Alta inicial de estudio {tenant.Code} vía seeder.",
                    nowUtc),
                cancellationToken).ConfigureAwait(false);
        }

        var professionalEmail = options.ProfessionalEmail.Trim().ToLowerInvariant();
        var professionalExists = await dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(x => x.Email == professionalEmail, cancellationToken)
            .ConfigureAwait(false);

        if (!professionalExists)
        {
            var professional = User.Create(
                professionalEmail,
                options.ProfessionalFullName,
                passwordHasher.Hash(options.ProfessionalPassword),
                UserRole.Professional,
                tenantId: tenant.Id,
                createdAtUtc: nowUtc);

            await dbContext.Users.AddAsync(professional, cancellationToken).ConfigureAwait(false);
            await dbContext.AuditLogs.AddAsync(
                AuditLog.Create(
                    tenant.Id,
                    professional.Id,
                    professional.Email,
                    "SEED_PROFESSIONAL_CREATED",
                    nameof(User),
                    professional.Id.ToString(),
                    $"Alta inicial de usuario profesional para {tenant.Code} vía seeder.",
                    nowUtc),
                cancellationToken).ConfigureAwait(false);
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

namespace ArchBudget.Infrastructure.Persistence.Seeding;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public bool Enabled { get; init; } = true;
    public string AdminEmail { get; init; } = "admin@archiplan.local";
    public string AdminPassword { get; init; } = "Admin1234!";
    public string AdminFullName { get; init; } = "Administrador Plataforma";

    public string DefaultTenantCode { get; init; } = "EST-001";
    public string DefaultTenantName { get; init; } = "Estudio Base de Arquitectura";
    public string? DefaultTenantTaxId { get; init; } = "30-00000000-0";

    public string ProfessionalEmail { get; init; } = "arquitecto@archiplan.local";
    public string ProfessionalPassword { get; init; } = "Arqui1234!";
    public string ProfessionalFullName { get; init; } = "Arquitecto Titular";
}

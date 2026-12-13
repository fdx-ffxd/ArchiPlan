using System.Reflection;
using ArchBudget.Application.Common;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence;

public class ArchBudgetDbContext : DbContext
{
    private static readonly MethodInfo ApplyTenantFilterMethod = typeof(ArchBudgetDbContext)
        .GetMethod(nameof(ApplyTenantQueryFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly MethodInfo ApplyGlobalOrTenantFilterMethod = typeof(ArchBudgetDbContext)
        .GetMethod(nameof(ApplyGlobalOrTenantQueryFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly ITenantContext _tenantContext;

    public ArchBudgetDbContext(
        DbContextOptions<ArchBudgetDbContext> options,
        ITenantContext? tenantContext = null)
        : base(options)
    {
        _tenantContext = tenantContext ?? AnonymousTenantContext.Instance;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<CatalogTemplate> CatalogTemplates => Set<CatalogTemplate>();
    public DbSet<CatalogChapter> CatalogChapters => Set<CatalogChapter>();
    public DbSet<CatalogSubChapter> CatalogSubChapters => Set<CatalogSubChapter>();
    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();
    public DbSet<CatalogResource> CatalogResources => Set<CatalogResource>();
    public DbSet<CatalogItemResource> CatalogItemResources => Set<CatalogItemResource>();
    public DbSet<CatalogChapterDependency> CatalogChapterDependencies => Set<CatalogChapterDependency>();
    public DbSet<CatalogItemDependency> CatalogItemDependencies => Set<CatalogItemDependency>();

    public DbSet<StudioProfile> StudioProfiles => Set<StudioProfile>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<BudgetVersion> BudgetVersions => Set<BudgetVersion>();
    public DbSet<ProjectChapter> ProjectChapters => Set<ProjectChapter>();
    public DbSet<ProjectSubChapter> ProjectSubChapters => Set<ProjectSubChapter>();
    public DbSet<ProjectItem> ProjectItems => Set<ProjectItem>();
    public DbSet<ProjectItemResource> ProjectItemResources => Set<ProjectItemResource>();

    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<PriceIndexRecord> PriceIndexRecords => Set<PriceIndexRecord>();

    public DbSet<IndirectCostItem> IndirectCostItems => Set<IndirectCostItem>();
    public DbSet<ProfessionalFeeConfig> ProfessionalFeeConfigs => Set<ProfessionalFeeConfig>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierQuote> SupplierQuotes => Set<SupplierQuote>();

    public DbSet<ActualExecutionExpense> ActualExecutionExpenses => Set<ActualExecutionExpense>();

    public DbSet<WorkCertificate> WorkCertificates => Set<WorkCertificate>();
    public DbSet<WorkCertificateLine> WorkCertificateLines => Set<WorkCertificateLine>();

    public DbSet<ScheduleTask> ScheduleTasks => Set<ScheduleTask>();
    public DbSet<ScheduleTaskDependency> ScheduleTaskDependencies => Set<ScheduleTaskDependency>();
    public DbSet<ProjectWorkHoliday> ProjectWorkHolidays => Set<ProjectWorkHoliday>();

    private Guid? CurrentTenantId => _tenantContext.TenantId;
    private bool IsPlatformAdmin => _tenantContext.IsPlatformAdmin;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        configurationBuilder.Properties<decimal>()
            .HavePrecision(18, 4)
            .HaveColumnType("numeric(18,4)");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ArchBudgetDbContext).Assembly);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantScopedEntity).IsAssignableFrom(entityType.ClrType))
            {
                var closedMethod = ApplyTenantFilterMethod.MakeGenericMethod(entityType.ClrType);
                closedMethod.Invoke(this, [modelBuilder]);
            }
            else if (typeof(IGlobalOrTenantEntity).IsAssignableFrom(entityType.ClrType))
            {
                var closedMethod = ApplyGlobalOrTenantFilterMethod.MakeGenericMethod(entityType.ClrType);
                closedMethod.Invoke(this, [modelBuilder]);
            }
        }

        base.OnModelCreating(modelBuilder);
    }

    private void ApplyTenantQueryFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ITenantScopedEntity
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(entity =>
            IsPlatformAdmin || (CurrentTenantId != null && entity.TenantId == CurrentTenantId));
    }

    private void ApplyGlobalOrTenantQueryFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, IGlobalOrTenantEntity
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(entity =>
            IsPlatformAdmin || entity.TenantId == null || (CurrentTenantId != null && entity.TenantId == CurrentTenantId));
    }
}

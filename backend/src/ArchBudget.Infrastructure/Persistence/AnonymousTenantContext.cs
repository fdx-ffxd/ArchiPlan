using ArchBudget.Application.Common;

namespace ArchBudget.Infrastructure.Persistence;

public sealed class AnonymousTenantContext : ITenantContext
{
    public static readonly AnonymousTenantContext Instance = new();

    public Guid? TenantId => null;
    public Guid? UserId => null;
    public string? UserEmail => null;
    public bool IsPlatformAdmin => false;
}

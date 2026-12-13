namespace ArchBudget.Application.Common;

public interface ITenantContext
{
    Guid? TenantId { get; }
    Guid? UserId { get; }
    string? UserEmail { get; }
    bool IsPlatformAdmin { get; }
}

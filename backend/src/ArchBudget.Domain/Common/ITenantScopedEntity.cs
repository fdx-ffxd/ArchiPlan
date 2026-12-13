namespace ArchBudget.Domain.Common;

public interface ITenantScopedEntity
{
    Guid? TenantId { get; }
}

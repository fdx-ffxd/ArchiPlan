namespace ArchBudget.Domain.Common;

public interface IGlobalOrTenantEntity
{
    Guid? TenantId { get; }
}

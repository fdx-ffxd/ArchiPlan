using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Procurement;

public interface ISupplierRepository
{
    Task<IReadOnlyList<Supplier>> GetSuppliersWithQuotesAsync(string? search, CancellationToken cancellationToken);
    Task<Supplier?> GetSupplierByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<SupplierQuote>> GetQuotesAsync(string? resourceCode, CancellationToken cancellationToken);
    Task<SupplierQuote?> GetQuoteByIdAsync(Guid quoteId, CancellationToken cancellationToken);
    Task AddSupplierAsync(Supplier supplier, CancellationToken cancellationToken);
    void RemoveSupplier(Supplier supplier);
    Task AddQuoteAsync(SupplierQuote quote, CancellationToken cancellationToken);
    void RemoveQuote(SupplierQuote quote);
    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

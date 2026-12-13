using ArchBudget.Application.Procurement;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Repositories;

internal sealed class SupplierRepository(ArchBudgetDbContext dbContext) : ISupplierRepository
{
    public async Task<IReadOnlyList<Supplier>> GetSuppliersWithQuotesAsync(
        string? search,
        CancellationToken cancellationToken)
    {
        var suppliers = await dbContext.Suppliers
            .AsNoTracking()
            .Include(s => s.Quotes)
            .OrderBy(s => s.LegalName)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(search))
        {
            return suppliers;
        }

        var term = search.Trim();
        return suppliers
            .Where(s =>
                s.LegalName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || s.Specialty.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (s.TaxId is not null && s.TaxId.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public Task<Supplier?> GetSupplierByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Suppliers
            .Include(s => s.Quotes)
            .SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlyList<SupplierQuote>> GetQuotesAsync(
        string? resourceCode,
        CancellationToken cancellationToken)
    {
        var query = dbContext.SupplierQuotes
            .AsNoTracking()
            .Include(q => q.Supplier)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(resourceCode))
        {
            var normalized = resourceCode.Trim().ToUpperInvariant();
            query = query.Where(q => q.ResourceCode == normalized);
        }

        return await query
            .OrderBy(q => q.ResourceCode)
            .ThenByDescending(q => q.QuoteDate)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<SupplierQuote?> GetQuoteByIdAsync(Guid quoteId, CancellationToken cancellationToken) =>
        dbContext.SupplierQuotes
            .Include(q => q.Supplier)
            .SingleOrDefaultAsync(q => q.Id == quoteId, cancellationToken);

    public async Task AddSupplierAsync(Supplier supplier, CancellationToken cancellationToken) =>
        await dbContext.Suppliers.AddAsync(supplier, cancellationToken).ConfigureAwait(false);

    public void RemoveSupplier(Supplier supplier) =>
        dbContext.Suppliers.Remove(supplier);

    public async Task AddQuoteAsync(SupplierQuote quote, CancellationToken cancellationToken) =>
        await dbContext.SupplierQuotes.AddAsync(quote, cancellationToken).ConfigureAwait(false);

    public void RemoveQuote(SupplierQuote quote) =>
        dbContext.SupplierQuotes.Remove(quote);

    public async Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
        await dbContext.AuditLogs.AddAsync(auditLog, cancellationToken).ConfigureAwait(false);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}

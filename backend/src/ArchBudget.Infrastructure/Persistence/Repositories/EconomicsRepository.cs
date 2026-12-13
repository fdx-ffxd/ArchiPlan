using ArchBudget.Application.Economics;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Repositories;

internal sealed class EconomicsRepository(ArchBudgetDbContext dbContext) : IEconomicsRepository
{
    public async Task<IReadOnlyList<ExchangeRate>> GetExchangeRatesAsync(
        string? baseCurrency,
        string? quoteCurrency,
        string? rateType,
        CancellationToken cancellationToken)
    {
        var query = dbContext.ExchangeRates.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(baseCurrency))
        {
            var normalizedBase = baseCurrency.Trim().ToUpperInvariant();
            query = query.Where(x => x.BaseCurrency == normalizedBase);
        }

        if (!string.IsNullOrWhiteSpace(quoteCurrency))
        {
            var normalizedQuote = quoteCurrency.Trim().ToUpperInvariant();
            query = query.Where(x => x.QuoteCurrency == normalizedQuote);
        }

        if (!string.IsNullOrWhiteSpace(rateType))
        {
            var normalizedType = rateType.Trim().ToUpperInvariant();
            query = query.Where(x => x.RateType == normalizedType);
        }

        return await query
            .OrderByDescending(x => x.EffectiveDate)
            .ThenBy(x => x.RateType)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ExchangeRate>> GetExchangeRatesByScopeAsync(
        Guid? tenantId,
        bool includeGlobal,
        CancellationToken cancellationToken)
    {
        var query = dbContext.ExchangeRates.AsNoTracking();

        if (tenantId.HasValue && includeGlobal)
        {
            query = query.Where(x => x.TenantId == tenantId || x.TenantId == null);
        }
        else if (tenantId.HasValue)
        {
            query = query.Where(x => x.TenantId == tenantId);
        }
        else
        {
            query = query.Where(x => x.TenantId == null);
        }

        return await query
            .OrderByDescending(x => x.EffectiveDate)
            .ThenBy(x => x.RateType)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<ExchangeRate?> GetExchangeRateByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.ExchangeRates.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<ExchangeRate?> FindExchangeRateAsync(
        Guid? tenantId,
        string baseCurrency,
        string quoteCurrency,
        DateOnly effectiveDate,
        string rateType,
        CancellationToken cancellationToken) =>
        dbContext.ExchangeRates.SingleOrDefaultAsync(
            x => x.TenantId == tenantId
                && x.BaseCurrency == baseCurrency
                && x.QuoteCurrency == quoteCurrency
                && x.EffectiveDate == effectiveDate
                && x.RateType == rateType,
            cancellationToken);

    public async Task<ExchangeRate?> GetLatestExchangeRateAsync(
        string baseCurrency,
        string quoteCurrency,
        CancellationToken cancellationToken)
    {
        var normalizedBase = baseCurrency.Trim().ToUpperInvariant();
        var normalizedQuote = quoteCurrency.Trim().ToUpperInvariant();

        var candidates = await dbContext.ExchangeRates
            .AsNoTracking()
            .Where(x => x.BaseCurrency == normalizedBase && x.QuoteCurrency == normalizedQuote)
            .OrderByDescending(x => x.EffectiveDate)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return candidates
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.TenantId.HasValue)
            .ThenBy(x => x.RateType, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    public async Task AddExchangeRateAsync(ExchangeRate exchangeRate, CancellationToken cancellationToken) =>
        await dbContext.ExchangeRates.AddAsync(exchangeRate, cancellationToken).ConfigureAwait(false);

    public void RemoveExchangeRate(ExchangeRate exchangeRate) =>
        dbContext.ExchangeRates.Remove(exchangeRate);

    public async Task<IReadOnlyList<PriceIndexRecord>> GetPriceIndicesAsync(
        PriceIndexType? indexType,
        CancellationToken cancellationToken)
    {
        var query = dbContext.PriceIndexRecords.AsNoTracking();
        if (indexType.HasValue)
        {
            query = query.Where(x => x.IndexType == indexType.Value);
        }

        return await query
            .OrderBy(x => x.IndexType)
            .ThenByDescending(x => x.PeriodYear)
            .ThenByDescending(x => x.PeriodMonth)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PriceIndexRecord>> GetPriceIndicesByScopeAsync(
        Guid? tenantId,
        bool includeGlobal,
        CancellationToken cancellationToken)
    {
        var query = dbContext.PriceIndexRecords.AsNoTracking();

        if (tenantId.HasValue && includeGlobal)
        {
            query = query.Where(x => x.TenantId == tenantId || x.TenantId == null);
        }
        else if (tenantId.HasValue)
        {
            query = query.Where(x => x.TenantId == tenantId);
        }
        else
        {
            query = query.Where(x => x.TenantId == null);
        }

        return await query
            .OrderBy(x => x.IndexType)
            .ThenBy(x => x.PeriodYear)
            .ThenBy(x => x.PeriodMonth)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<PriceIndexRecord?> GetPriceIndexByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.PriceIndexRecords.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<PriceIndexRecord?> FindPriceIndexAsync(
        Guid? tenantId,
        PriceIndexType indexType,
        int periodYear,
        int periodMonth,
        CancellationToken cancellationToken) =>
        dbContext.PriceIndexRecords.SingleOrDefaultAsync(
            x => x.TenantId == tenantId
                && x.IndexType == indexType
                && x.PeriodYear == periodYear
                && x.PeriodMonth == periodMonth,
            cancellationToken);

    public async Task AddPriceIndexAsync(PriceIndexRecord record, CancellationToken cancellationToken) =>
        await dbContext.PriceIndexRecords.AddAsync(record, cancellationToken).ConfigureAwait(false);

    public void RemovePriceIndex(PriceIndexRecord record) =>
        dbContext.PriceIndexRecords.Remove(record);

    public async Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
        await dbContext.AuditLogs.AddAsync(auditLog, cancellationToken).ConfigureAwait(false);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (dbContext.Database.CurrentTransaction is not null)
        {
            await action(cancellationToken).ConfigureAwait(false);
            return;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}

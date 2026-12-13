using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Economics;

public interface IEconomicsRepository
{
    Task<IReadOnlyList<ExchangeRate>> GetExchangeRatesAsync(
        string? baseCurrency,
        string? quoteCurrency,
        string? rateType,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ExchangeRate>> GetExchangeRatesByScopeAsync(
        Guid? tenantId,
        bool includeGlobal,
        CancellationToken cancellationToken);

    Task<ExchangeRate?> GetExchangeRateByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<ExchangeRate?> FindExchangeRateAsync(
        Guid? tenantId,
        string baseCurrency,
        string quoteCurrency,
        DateOnly effectiveDate,
        string rateType,
        CancellationToken cancellationToken);

    Task<ExchangeRate?> GetLatestExchangeRateAsync(
        string baseCurrency,
        string quoteCurrency,
        CancellationToken cancellationToken);

    Task AddExchangeRateAsync(ExchangeRate exchangeRate, CancellationToken cancellationToken);
    void RemoveExchangeRate(ExchangeRate exchangeRate);

    Task<IReadOnlyList<PriceIndexRecord>> GetPriceIndicesAsync(
        PriceIndexType? indexType,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PriceIndexRecord>> GetPriceIndicesByScopeAsync(
        Guid? tenantId,
        bool includeGlobal,
        CancellationToken cancellationToken);

    Task<PriceIndexRecord?> GetPriceIndexByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<PriceIndexRecord?> FindPriceIndexAsync(
        Guid? tenantId,
        PriceIndexType indexType,
        int periodYear,
        int periodMonth,
        CancellationToken cancellationToken);

    Task AddPriceIndexAsync(PriceIndexRecord record, CancellationToken cancellationToken);
    void RemovePriceIndex(PriceIndexRecord record);

    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

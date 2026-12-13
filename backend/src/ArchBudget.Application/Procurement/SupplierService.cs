using ArchBudget.Application.Budget;
using ArchBudget.Application.Common;
using ArchBudget.Application.Projects;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Procurement;

public sealed class SupplierService(
    ISupplierRepository supplierRepository,
    IProjectRepository projectRepository,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<IReadOnlyList<SupplierDto>>> GetSuppliersAsync(
        string? search,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.TenantId.HasValue && !tenantContext.IsPlatformAdmin)
        {
            return ForbiddenNoTenant<IReadOnlyList<SupplierDto>>();
        }

        var suppliers = await supplierRepository.GetSuppliersWithQuotesAsync(search, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success<IReadOnlyList<SupplierDto>>(
            suppliers.Select(MapSupplier).ToList());
    }

    public async Task<OperationResult<SupplierDto>> CreateSupplierAsync(
        CreateSupplierRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!tenantContext.TenantId.HasValue)
        {
            return ForbiddenNoTenant<SupplierDto>();
        }

        var nowUtc = DateTimeOffset.UtcNow;
        Supplier supplier;
        try
        {
            supplier = Supplier.Create(
                tenantContext.TenantId.Value,
                request.LegalName,
                request.TaxId,
                request.Specialty,
                request.ContactName,
                request.Email,
                request.Phone,
                request.Notes,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<SupplierDto>(OperationErrorKind.Validation, ex.Message);
        }

        await supplierRepository.AddSupplierAsync(supplier, cancellationToken).ConfigureAwait(false);
        await supplierRepository.AddAuditLogAsync(
            AuditLog.Create(
                supplier.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "SUPPLIER_CREATED",
                nameof(Supplier),
                supplier.Id.ToString(),
                $"Alta de proveedor '{supplier.LegalName}' ({supplier.Specialty}).",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await supplierRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapSupplier(supplier));
    }

    public async Task<OperationResult<SupplierDto>> UpdateSupplierAsync(
        Guid supplierId,
        UpdateSupplierRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var supplier = await supplierRepository.GetSupplierByIdAsync(supplierId, cancellationToken)
            .ConfigureAwait(false);
        if (supplier is null)
        {
            return NotFound<SupplierDto>("Proveedor no encontrado.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            supplier.Update(
                request.LegalName,
                request.TaxId,
                request.Specialty,
                request.ContactName,
                request.Email,
                request.Phone,
                request.Notes,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<SupplierDto>(OperationErrorKind.Validation, ex.Message);
        }

        await supplierRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success(MapSupplier(supplier));
    }

    public async Task<OperationResult<bool>> DeleteSupplierAsync(
        Guid supplierId,
        CancellationToken cancellationToken)
    {
        var supplier = await supplierRepository.GetSupplierByIdAsync(supplierId, cancellationToken)
            .ConfigureAwait(false);
        if (supplier is null)
        {
            return NotFound<bool>("Proveedor no encontrado.");
        }

        supplierRepository.RemoveSupplier(supplier);
        await supplierRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success(true);
    }

    public async Task<OperationResult<SupplierQuoteDto>> CreateQuoteAsync(
        Guid supplierId,
        CreateSupplierQuoteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var supplier = await supplierRepository.GetSupplierByIdAsync(supplierId, cancellationToken)
            .ConfigureAwait(false);
        if (supplier is null)
        {
            return NotFound<SupplierQuoteDto>("Proveedor no encontrado.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        SupplierQuote quote;
        try
        {
            quote = SupplierQuote.Create(
                supplier.TenantId!.Value,
                supplier.Id,
                request.ResourceCode,
                request.ResourceName,
                request.Unit,
                request.CurrencyCode,
                request.UnitPrice,
                request.QuoteDate,
                request.ValidUntilDate,
                request.PaymentTerms,
                request.Notes,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<SupplierQuoteDto>(OperationErrorKind.Validation, ex.Message);
        }

        await supplierRepository.AddQuoteAsync(quote, cancellationToken).ConfigureAwait(false);
        await supplierRepository.AddAuditLogAsync(
            AuditLog.Create(
                supplier.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "SUPPLIER_QUOTE_CREATED",
                nameof(SupplierQuote),
                quote.Id.ToString(),
                $"Cotización {supplier.LegalName} para {quote.ResourceCode}: {quote.CurrencyCode} {quote.UnitPrice:F4}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await supplierRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapQuote(quote, supplier.LegalName));
    }

    public async Task<OperationResult<SupplierQuoteDto>> UpdateQuoteAsync(
        Guid supplierId,
        Guid quoteId,
        UpdateSupplierQuoteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var quote = await supplierRepository.GetQuoteByIdAsync(quoteId, cancellationToken)
            .ConfigureAwait(false);
        if (quote is null || quote.SupplierId != supplierId)
        {
            return NotFound<SupplierQuoteDto>("Cotización de proveedor no encontrada.");
        }

        try
        {
            quote.Update(
                request.ResourceName,
                request.Unit,
                request.CurrencyCode,
                request.UnitPrice,
                request.QuoteDate,
                request.ValidUntilDate,
                request.PaymentTerms,
                request.Notes,
                DateTimeOffset.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<SupplierQuoteDto>(OperationErrorKind.Validation, ex.Message);
        }

        await supplierRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success(MapQuote(quote, quote.Supplier?.LegalName ?? string.Empty));
    }

    public async Task<OperationResult<bool>> DeleteQuoteAsync(
        Guid supplierId,
        Guid quoteId,
        CancellationToken cancellationToken)
    {
        var quote = await supplierRepository.GetQuoteByIdAsync(quoteId, cancellationToken)
            .ConfigureAwait(false);
        if (quote is null || quote.SupplierId != supplierId)
        {
            return NotFound<bool>("Cotización de proveedor no encontrada.");
        }

        supplierRepository.RemoveQuote(quote);
        await supplierRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success(true);
    }

    public async Task<OperationResult<IReadOnlyList<ResourceQuoteComparisonDto>>> GetQuoteComparisonsAsync(
        string? resourceCode,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.TenantId.HasValue && !tenantContext.IsPlatformAdmin)
        {
            return ForbiddenNoTenant<IReadOnlyList<ResourceQuoteComparisonDto>>();
        }

        var quotes = await supplierRepository.GetQuotesAsync(resourceCode, cancellationToken)
            .ConfigureAwait(false);

        var grouped = quotes
            .GroupBy(q => q.ResourceCode, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var orderedQuotes = g
                    .OrderBy(q => q.CurrencyCode, StringComparer.Ordinal)
                    .ThenBy(q => q.UnitPrice)
                    .ThenByDescending(q => q.QuoteDate)
                    .Select(q => MapQuote(q, q.Supplier?.LegalName ?? "Proveedor"))
                    .ToList();

                var best = orderedQuotes[0];
                return new ResourceQuoteComparisonDto(
                    g.Key,
                    best.ResourceName,
                    best.Unit,
                    best.Id,
                    best.SupplierName,
                    best.CurrencyCode,
                    best.UnitPrice,
                    orderedQuotes);
            })
            .ToList();

        return OperationResult.Success<IReadOnlyList<ResourceQuoteComparisonDto>>(grouped);
    }

    public async Task<OperationResult<ApplySupplierQuoteResultDto>> ApplySupplierQuoteToVersionAsync(
        Guid projectId,
        Guid versionId,
        ApplySupplierQuoteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<ApplySupplierQuoteResultDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return OperationResult.Failure<ApplySupplierQuoteResultDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} es inmutable y no permite aplicar cotizaciones de proveedores.");
        }

        var quote = await supplierRepository.GetQuoteByIdAsync(request.SupplierQuoteId, cancellationToken)
            .ConfigureAwait(false);
        if (quote is null)
        {
            return NotFound<ApplySupplierQuoteResultDto>("Cotización de proveedor no encontrada.");
        }

        var matchingResources = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .SelectMany(i => i.Resources)
            .Where(r => string.Equals(r.ResourceCode, quote.ResourceCode, StringComparison.Ordinal))
            .ToList();

        if (matchingResources.Count == 0)
        {
            return OperationResult.Failure<ApplySupplierQuoteResultDto>(
                OperationErrorKind.Validation,
                $"La versión {version.VersionCode} no contiene ningún insumo con código '{quote.ResourceCode}'.");
        }

        var previousDirectTotal = BudgetCalculationEngine.Calculate(version).TotalPrimaryCurrency;
        var supplierName = quote.Supplier?.LegalName ?? "Proveedor";
        var nowUtc = DateTimeOffset.UtcNow;
        CalculatedFinancialSummary? recalculated = null;

        await projectRepository.ExecuteInTransactionAsync(
            async ct =>
            {
                foreach (var resource in matchingResources)
                {
                    resource.SyncPriceFromCatalog(quote.UnitPrice, quote.CurrencyCode);
                }

                recalculated = IndirectAndFeeCalculationEngine.RecalculateAndApply(version);
                version.Touch(nowUtc);

                await projectRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        version.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "SUPPLIER_QUOTE_APPLIED",
                        nameof(BudgetVersion),
                        version.Id.ToString(),
                        $"Aplicada cotización de {supplierName} para {quote.ResourceCode} ({quote.CurrencyCode} {quote.UnitPrice:F4}) en {matchingResources.Count} APU(s) de {version.VersionCode}.",
                        nowUtc),
                    ct).ConfigureAwait(false);

                await projectRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(new ApplySupplierQuoteResultDto(
            quote.Id,
            supplierName,
            quote.ResourceCode,
            quote.CurrencyCode,
            quote.UnitPrice,
            matchingResources.Count,
            previousDirectTotal,
            recalculated!.DirectTotalPrimary,
            BudgetTreeService.MapTree(recalculated.DirectBudget)));
    }

    private static SupplierDto MapSupplier(Supplier s) =>
        new(
            s.Id,
            s.LegalName,
            s.TaxId,
            s.Specialty,
            s.ContactName,
            s.Email,
            s.Phone,
            s.Notes,
            s.CreatedAtUtc,
            s.Quotes
                .OrderBy(q => q.ResourceCode, StringComparer.Ordinal)
                .ThenByDescending(q => q.QuoteDate)
                .Select(q => MapQuote(q, s.LegalName))
                .ToList());

    private static SupplierQuoteDto MapQuote(SupplierQuote q, string supplierName) =>
        new(
            q.Id,
            q.SupplierId,
            supplierName,
            q.ResourceCode,
            q.ResourceName,
            q.Unit,
            q.CurrencyCode,
            q.UnitPrice,
            q.QuoteDate,
            q.ValidUntilDate,
            q.PaymentTerms,
            q.Notes,
            q.CreatedAtUtc);

    private static OperationResult<T> NotFound<T>(string message) =>
        OperationResult.Failure<T>(OperationErrorKind.NotFound, message);

    private static OperationResult<T> ForbiddenNoTenant<T>() =>
        OperationResult.Failure<T>(
            OperationErrorKind.Forbidden,
            "Se requiere una sesión asociada a un estudio (Tenant) para gestionar proveedores.");
}

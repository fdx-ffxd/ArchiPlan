using ArchBudget.Application.Budget;
using ArchBudget.Application.Common;
using ArchBudget.Application.Projects;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Economics;

public sealed class EconomicsService(
    IEconomicsRepository economicsRepository,
    IProjectRepository projectRepository,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<IReadOnlyList<ExchangeRateDto>>> GetExchangeRatesAsync(
        string? baseCurrency,
        string? quoteCurrency,
        string? rateType,
        CancellationToken cancellationToken)
    {
        var list = await economicsRepository.GetExchangeRatesAsync(baseCurrency, quoteCurrency, rateType, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success<IReadOnlyList<ExchangeRateDto>>(
            list.Select(MapExchangeRate).ToList());
    }

    public async Task<OperationResult<ExchangeRateDto>> CreateExchangeRateAsync(
        CreateExchangeRateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var scopeResolution = ResolveWriteScope(request.Scope);
        if (!scopeResolution.IsSuccess)
        {
            return OperationResult.Failure<ExchangeRateDto>(scopeResolution.ErrorKind, scopeResolution.ErrorMessage!);
        }

        var targetTenantId = scopeResolution.Value;
        var nowUtc = DateTimeOffset.UtcNow;

        ExchangeRate entity;
        try
        {
            entity = ExchangeRate.Create(
                targetTenantId,
                request.BaseCurrency,
                request.QuoteCurrency,
                request.EffectiveDate,
                request.Rate,
                request.RateType,
                request.SourceNote,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ExchangeRateDto>(OperationErrorKind.Validation, ex.Message);
        }

        var duplicate = await economicsRepository.FindExchangeRateAsync(
            targetTenantId,
            entity.BaseCurrency,
            entity.QuoteCurrency,
            entity.EffectiveDate,
            entity.RateType,
            cancellationToken).ConfigureAwait(false);
        if (duplicate is not null)
        {
            return OperationResult.Failure<ExchangeRateDto>(
                OperationErrorKind.Conflict,
                $"Ya existe un tipo de cambio {entity.BaseCurrency}/{entity.QuoteCurrency} ({entity.RateType}) para la fecha {entity.EffectiveDate:yyyy-MM-dd}.");
        }

        await economicsRepository.AddExchangeRateAsync(entity, cancellationToken).ConfigureAwait(false);
        await economicsRepository.AddAuditLogAsync(
            AuditLog.Create(
                targetTenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "EXCHANGE_RATE_CREATED",
                nameof(ExchangeRate),
                entity.Id.ToString(),
                $"Alta TC {entity.BaseCurrency}/{entity.QuoteCurrency} {entity.RateType} fecha {entity.EffectiveDate:yyyy-MM-dd}: {entity.Rate:F6}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await economicsRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapExchangeRate(entity));
    }

    public async Task<OperationResult<ExchangeRateDto>> UpdateExchangeRateAsync(
        Guid id,
        UpdateExchangeRateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var entity = await economicsRepository.GetExchangeRateByIdAsync(id, cancellationToken)
            .ConfigureAwait(false);
        if (entity is null)
        {
            return OperationResult.Failure<ExchangeRateDto>(OperationErrorKind.NotFound, "Tipo de cambio no encontrado.");
        }

        var accessError = ValidateWriteAccess(entity.TenantId);
        if (accessError is not null)
        {
            return OperationResult.Failure<ExchangeRateDto>(OperationErrorKind.Forbidden, accessError);
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var previousRate = entity.Rate;
        try
        {
            entity.Update(request.Rate, request.SourceNote, nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ExchangeRateDto>(OperationErrorKind.Validation, ex.Message);
        }

        await economicsRepository.AddAuditLogAsync(
            AuditLog.Create(
                entity.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "EXCHANGE_RATE_UPDATED",
                nameof(ExchangeRate),
                entity.Id.ToString(),
                $"Actualización TC {entity.BaseCurrency}/{entity.QuoteCurrency} {entity.RateType} ({entity.EffectiveDate:yyyy-MM-dd}): {previousRate:F6} -> {entity.Rate:F6}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await economicsRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapExchangeRate(entity));
    }

    public async Task<OperationResult<bool>> DeleteExchangeRateAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var entity = await economicsRepository.GetExchangeRateByIdAsync(id, cancellationToken)
            .ConfigureAwait(false);
        if (entity is null)
        {
            return OperationResult.Failure<bool>(OperationErrorKind.NotFound, "Tipo de cambio no encontrado.");
        }

        var accessError = ValidateWriteAccess(entity.TenantId);
        if (accessError is not null)
        {
            return OperationResult.Failure<bool>(OperationErrorKind.Forbidden, accessError);
        }

        economicsRepository.RemoveExchangeRate(entity);
        await economicsRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success(true);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> AssignExchangeRateToVersionAsync(
        Guid projectId,
        Guid versionId,
        AssignVersionExchangeRateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} es inmutable y no permite modificar el tipo de cambio fijado.");
        }

        var exchangeRate = await economicsRepository.GetExchangeRateByIdAsync(request.ExchangeRateId, cancellationToken)
            .ConfigureAwait(false);
        if (exchangeRate is null)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.NotFound,
                "Tipo de cambio seleccionado no encontrado.");
        }

        if (!string.Equals(exchangeRate.BaseCurrency, version.BaseCurrencyCode, StringComparison.Ordinal)
            || !string.Equals(exchangeRate.QuoteCurrency, version.SecondaryCurrencyCode, StringComparison.Ordinal))
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.Validation,
                $"El tipo de cambio {exchangeRate.BaseCurrency}/{exchangeRate.QuoteCurrency} no coincide con el par de la versión ({version.BaseCurrencyCode}/{version.SecondaryCurrencyCode}).");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        CalculatedBudgetTree? recalculated = null;

        await projectRepository.ExecuteInTransactionAsync(
            async ct =>
            {
                version.AssignExchangeRate(
                    exchangeRate.Id,
                    exchangeRate.Rate,
                    exchangeRate.EffectiveDate,
                    exchangeRate.RateType,
                    exchangeRate.SourceNote,
                    nowUtc);

                recalculated = BudgetCalculationEngine.RecalculateAndApply(version);

                await projectRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        version.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "VERSION_EXCHANGE_RATE_ASSIGNED",
                        nameof(BudgetVersion),
                        version.Id.ToString(),
                        $"Versión {version.VersionCode} vinculada a TC {exchangeRate.RateType} fecha {exchangeRate.EffectiveDate:yyyy-MM-dd} = {exchangeRate.Rate:F6}.",
                        nowUtc),
                    ct).ConfigureAwait(false);

                await projectRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(BudgetTreeService.MapTree(recalculated!));
    }

    public async Task<OperationResult<IReadOnlyList<PriceIndexRecordDto>>> GetPriceIndicesAsync(
        string? indexType,
        CancellationToken cancellationToken)
    {
        PriceIndexType? parsedType = null;
        if (!string.IsNullOrWhiteSpace(indexType))
        {
            try
            {
                parsedType = PriceIndexRecord.ParseIndexType(indexType);
            }
            catch (ArgumentException ex)
            {
                return OperationResult.Failure<IReadOnlyList<PriceIndexRecordDto>>(OperationErrorKind.Validation, ex.Message);
            }
        }

        var list = await economicsRepository.GetPriceIndicesAsync(parsedType, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success<IReadOnlyList<PriceIndexRecordDto>>(
            list.Select(MapPriceIndex).ToList());
    }

    public async Task<OperationResult<PriceIndexRecordDto>> CreatePriceIndexAsync(
        CreatePriceIndexRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var scopeResolution = ResolveWriteScope(request.Scope);
        if (!scopeResolution.IsSuccess)
        {
            return OperationResult.Failure<PriceIndexRecordDto>(scopeResolution.ErrorKind, scopeResolution.ErrorMessage!);
        }

        var targetTenantId = scopeResolution.Value;
        PriceIndexType parsedType;
        try
        {
            parsedType = PriceIndexRecord.ParseIndexType(request.IndexType);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<PriceIndexRecordDto>(OperationErrorKind.Validation, ex.Message);
        }

        var duplicate = await economicsRepository.FindPriceIndexAsync(
            targetTenantId,
            parsedType,
            request.PeriodYear,
            request.PeriodMonth,
            cancellationToken).ConfigureAwait(false);
        if (duplicate is not null)
        {
            return OperationResult.Failure<PriceIndexRecordDto>(
                OperationErrorKind.Conflict,
                $"Ya existe un registro {parsedType} para el período {request.PeriodYear:D4}-{request.PeriodMonth:D2}.");
        }

        var variation = request.MonthlyVariationPercent;
        if (!variation.HasValue)
        {
            var prevMonth = request.PeriodMonth == 1 ? 12 : request.PeriodMonth - 1;
            var prevYear = request.PeriodMonth == 1 ? request.PeriodYear - 1 : request.PeriodYear;
            var previous = await economicsRepository.FindPriceIndexAsync(
                targetTenantId,
                parsedType,
                prevYear,
                prevMonth,
                cancellationToken).ConfigureAwait(false);

            variation = previous is not null && request.IndexValue > 0m
                ? IndexationCalculator.CalculateMonthlyVariationPercent(previous.IndexValue, request.IndexValue)
                : 0.0000m;
        }

        var nowUtc = DateTimeOffset.UtcNow;
        PriceIndexRecord entity;
        try
        {
            entity = PriceIndexRecord.Create(
                targetTenantId,
                parsedType,
                request.PeriodYear,
                request.PeriodMonth,
                request.IndexValue,
                variation.Value,
                request.Source,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<PriceIndexRecordDto>(OperationErrorKind.Validation, ex.Message);
        }

        await economicsRepository.AddPriceIndexAsync(entity, cancellationToken).ConfigureAwait(false);
        await economicsRepository.AddAuditLogAsync(
            AuditLog.Create(
                targetTenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "PRICE_INDEX_CREATED",
                nameof(PriceIndexRecord),
                entity.Id.ToString(),
                $"Alta índice {entity.IndexType} período {entity.PeriodCode}: valor {entity.IndexValue:F6} (var. {entity.MonthlyVariationPercent:F4}%).",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await economicsRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapPriceIndex(entity));
    }

    public async Task<OperationResult<PriceIndexRecordDto>> UpdatePriceIndexAsync(
        Guid id,
        UpdatePriceIndexRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var entity = await economicsRepository.GetPriceIndexByIdAsync(id, cancellationToken)
            .ConfigureAwait(false);
        if (entity is null)
        {
            return OperationResult.Failure<PriceIndexRecordDto>(OperationErrorKind.NotFound, "Índice no encontrado.");
        }

        var accessError = ValidateWriteAccess(entity.TenantId);
        if (accessError is not null)
        {
            return OperationResult.Failure<PriceIndexRecordDto>(OperationErrorKind.Forbidden, accessError);
        }

        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            entity.Update(request.IndexValue, request.MonthlyVariationPercent, request.Source, nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<PriceIndexRecordDto>(OperationErrorKind.Validation, ex.Message);
        }

        await economicsRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success(MapPriceIndex(entity));
    }

    public async Task<OperationResult<bool>> DeletePriceIndexAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var entity = await economicsRepository.GetPriceIndexByIdAsync(id, cancellationToken)
            .ConfigureAwait(false);
        if (entity is null)
        {
            return OperationResult.Failure<bool>(OperationErrorKind.NotFound, "Índice no encontrado.");
        }

        var accessError = ValidateWriteAccess(entity.TenantId);
        if (accessError is not null)
        {
            return OperationResult.Failure<bool>(OperationErrorKind.Forbidden, accessError);
        }

        economicsRepository.RemovePriceIndex(entity);
        await economicsRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success(true);
    }

    public async Task<OperationResult<IndexationResultDto>> EvaluateOrApplyIndexationAsync(
        Guid projectId,
        Guid versionId,
        ApplyIndexationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        PriceIndexType indexType;
        IndexationTargetScope targetScope;
        try
        {
            indexType = PriceIndexRecord.ParseIndexType(request.IndexType);
            targetScope = IndexationCalculator.ParseTargetScope(request.TargetScope);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<IndexationResultDto>(OperationErrorKind.Validation, ex.Message);
        }

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<IndexationResultDto>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        if (!request.DryRun && !version.IsMutable)
        {
            return OperationResult.Failure<IndexationResultDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} es inmutable. La actualización por {indexType} solo está permitida en estado BORRADOR.");
        }

        var basePeriod = await economicsRepository.GetPriceIndexByIdAsync(request.BasePeriodId, cancellationToken)
            .ConfigureAwait(false);
        var targetPeriod = await economicsRepository.GetPriceIndexByIdAsync(request.TargetPeriodId, cancellationToken)
            .ConfigureAwait(false);

        if (basePeriod is null || targetPeriod is null)
        {
            return OperationResult.Failure<IndexationResultDto>(
                OperationErrorKind.NotFound,
                "Debe seleccionar períodos base y destino existentes en la serie de índices.");
        }

        if (basePeriod.IndexType != indexType || targetPeriod.IndexType != indexType)
        {
            return OperationResult.Failure<IndexationResultDto>(
                OperationErrorKind.Validation,
                $"Ambos períodos deben corresponder al índice {indexType}.");
        }

        if (request.DryRun)
        {
            var preview = IndexationCalculator.EvaluateOrApply(
                version,
                basePeriod,
                targetPeriod,
                targetScope,
                apply: false);
            return OperationResult.Success(MapIndexationResult(preview, version));
        }

        var nowUtc = DateTimeOffset.UtcNow;
        IndexationExecutionSummary? appliedSummary = null;

        await projectRepository.ExecuteInTransactionAsync(
            async ct =>
            {
                appliedSummary = IndexationCalculator.EvaluateOrApply(
                    version,
                    basePeriod,
                    targetPeriod,
                    targetScope,
                    apply: true);

                version.Touch(nowUtc);

                await projectRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        version.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "BUDGET_INDEXATION_APPLIED",
                        nameof(BudgetVersion),
                        version.Id.ToString(),
                        $"Actualización por {indexType} ({basePeriod.PeriodCode} -> {targetPeriod.PeriodCode}, factor {appliedSummary.Factor:F6}, alcance {IndexationCalculator.ToScopeCode(targetScope)}): {appliedSummary.AffectedResourcesCount} insumo(s) actualizados, total {appliedSummary.OldDirectTotalPrimary:F4} -> {appliedSummary.NewDirectTotalPrimary:F4}.",
                        nowUtc),
                    ct).ConfigureAwait(false);

                await projectRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapIndexationResult(appliedSummary!, version));
    }

    private OperationResult<Guid?> ResolveWriteScope(string? requestedScope)
    {
        var normalized = requestedScope?.Trim().ToLowerInvariant();
        if (string.Equals(normalized, "global", StringComparison.Ordinal))
        {
            if (!tenantContext.IsPlatformAdmin)
            {
                return OperationResult.Failure<Guid?>(
                    OperationErrorKind.Forbidden,
                    "Solo un Administrador puede gestionar series globales de tipos de cambio o índices.");
            }

            return OperationResult.Success<Guid?>(null);
        }

        if (tenantContext.TenantId.HasValue)
        {
            return OperationResult.Success<Guid?>(tenantContext.TenantId.Value);
        }

        if (tenantContext.IsPlatformAdmin)
        {
            return OperationResult.Success<Guid?>(null);
        }

        return OperationResult.Failure<Guid?>(
            OperationErrorKind.Forbidden,
            "El usuario autenticado no posee un estudio (Tenant) asociado.");
    }

    private string? ValidateWriteAccess(Guid? entityTenantId)
    {
        if (entityTenantId is null)
        {
            return tenantContext.IsPlatformAdmin
                ? null
                : "Solo un Administrador puede modificar registros globales.";
        }

        if (tenantContext.IsPlatformAdmin || tenantContext.TenantId == entityTenantId)
        {
            return null;
        }

        return "No tiene permisos para modificar registros de otro estudio.";
    }

    private static ExchangeRateDto MapExchangeRate(ExchangeRate e) =>
        new(
            e.Id,
            e.TenantId.HasValue ? "TENANT" : "GLOBAL",
            e.BaseCurrency,
            e.QuoteCurrency,
            e.EffectiveDate,
            e.Rate,
            e.RateType,
            e.SourceNote,
            e.CreatedAtUtc);

    private static PriceIndexRecordDto MapPriceIndex(PriceIndexRecord r) =>
        new(
            r.Id,
            r.TenantId.HasValue ? "TENANT" : "GLOBAL",
            r.IndexType.ToString(),
            r.PeriodYear,
            r.PeriodMonth,
            r.PeriodCode,
            r.IndexValue,
            r.MonthlyVariationPercent,
            r.Source,
            r.CreatedAtUtc);

    private static IndexationResultDto MapIndexationResult(IndexationExecutionSummary s, BudgetVersion version) =>
        new(
            s.IndexType.ToString(),
            s.BasePeriodCode,
            s.BaseIndexValue,
            s.TargetPeriodCode,
            s.TargetIndexValue,
            s.Factor,
            IndexationCalculator.ToScopeCode(s.TargetScope),
            s.Applied,
            s.AffectedResourcesCount,
            s.SkippedResourcesCount,
            version.BaseCurrencyCode,
            version.SecondaryCurrencyCode,
            s.OldDirectTotalPrimary,
            s.NewDirectTotalPrimary,
            s.OldDirectTotalSecondary,
            s.NewDirectTotalSecondary,
            s.DeltaPrimary,
            s.DeltaPercent,
            s.Changes.Select(c => new IndexationLineChangeDto(
                c.ItemId,
                c.ItemCode,
                c.ResourceId,
                c.ResourceCode,
                c.ResourceType.ToString(),
                c.ResourceName,
                c.CurrencyCode,
                c.OldUnitPrice,
                c.NewUnitPrice,
                c.PriceDelta)).ToList());
}

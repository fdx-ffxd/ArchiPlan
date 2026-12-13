using System.Globalization;
using System.Text;
using ArchBudget.Application.Common;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Economics;

public sealed class EconomicTransferService(
    IEconomicsRepository repository,
    ITenantContext tenantContext)
{
    public const string SupportedSchemaVersion = "1.0";

    public async Task<OperationResult<EconomicExportDocument>> ExportJsonAsync(
        string? scope,
        CancellationToken cancellationToken)
    {
        var (scopeTenantId, includeGlobal, scopeName) = ResolveExportScope(scope);

        var rates = await repository.GetExchangeRatesByScopeAsync(scopeTenantId, includeGlobal, cancellationToken)
            .ConfigureAwait(false);
        var indices = await repository.GetPriceIndicesByScopeAsync(scopeTenantId, includeGlobal, cancellationToken)
            .ConfigureAwait(false);

        var doc = new EconomicExportDocument(
            SupportedSchemaVersion,
            DateTimeOffset.UtcNow,
            scopeName,
            rates
                .OrderByDescending(r => r.EffectiveDate)
                .ThenBy(r => r.RateType, StringComparer.Ordinal)
                .Select(r => new EconomicExportExchangeRateEntry(
                    r.BaseCurrency,
                    r.QuoteCurrency,
                    r.EffectiveDate,
                    r.Rate,
                    r.RateType,
                    r.SourceNote))
                .ToList(),
            indices
                .OrderBy(i => i.IndexType)
                .ThenBy(i => i.PeriodYear)
                .ThenBy(i => i.PeriodMonth)
                .Select(i => new EconomicExportPriceIndexEntry(
                    i.IndexType.ToString(),
                    i.PeriodYear,
                    i.PeriodMonth,
                    i.IndexValue,
                    i.MonthlyVariationPercent,
                    i.Source))
                .ToList());

        return OperationResult.Success(doc);
    }

    public async Task<OperationResult<string>> ExportSqlAsync(
        string? scope,
        CancellationToken cancellationToken)
    {
        var exportResult = await ExportJsonAsync(scope, cancellationToken).ConfigureAwait(false);
        if (!exportResult.IsSuccess)
        {
            return OperationResult.Failure<string>(exportResult.ErrorKind, exportResult.ErrorMessage!);
        }

        var doc = exportResult.Value!;
        var sb = new StringBuilder();
        sb.AppendLine("-- ArchiPlan Economic Data Export (PostgreSQL Idempotent Script)");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"-- SchemaVersion: {doc.SchemaVersion} | Scope: {doc.Scope}"));
        sb.AppendLine("BEGIN;");
        sb.AppendLine();

        foreach (var fx in doc.ExchangeRates)
        {
            var noteLiteral = string.IsNullOrWhiteSpace(fx.SourceNote)
                ? "NULL"
                : $"'{EscapeSql(fx.SourceNote)}'";

            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"INSERT INTO exchange_rates (base_currency, quote_currency, effective_date, rate, rate_type, source_note) VALUES ('{EscapeSql(fx.BaseCurrency)}', '{EscapeSql(fx.QuoteCurrency)}', '{fx.EffectiveDate:yyyy-MM-dd}', {fx.Rate:F6}, '{EscapeSql(fx.RateType)}', {noteLiteral}) ON CONFLICT (tenant_id, base_currency, quote_currency, effective_date, rate_type) DO UPDATE SET rate = EXCLUDED.rate, source_note = EXCLUDED.source_note;"));
        }

        if (doc.ExchangeRates.Count > 0 && doc.PriceIndices.Count > 0)
        {
            sb.AppendLine();
        }

        foreach (var idx in doc.PriceIndices)
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"INSERT INTO price_index_records (index_type, period_year, period_month, index_value, monthly_variation_percent, source) VALUES ('{EscapeSql(idx.IndexType)}', {idx.PeriodYear}, {idx.PeriodMonth}, {idx.IndexValue:F6}, {idx.MonthlyVariationPercent:F4}, '{EscapeSql(idx.Source)}') ON CONFLICT (tenant_id, index_type, period_year, period_month) DO UPDATE SET index_value = EXCLUDED.index_value, monthly_variation_percent = EXCLUDED.monthly_variation_percent, source = EXCLUDED.source;"));
        }

        sb.AppendLine();
        sb.AppendLine("COMMIT;");
        return OperationResult.Success(sb.ToString());
    }

    public async Task<OperationResult<EconomicImportResult>> ImportJsonAsync(
        EconomicImportJsonRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var scopeResolution = ResolveWriteScope(request.Scope);
        if (!scopeResolution.IsSuccess)
        {
            return OperationResult.Failure<EconomicImportResult>(scopeResolution.ErrorKind, scopeResolution.ErrorMessage!);
        }

        var validationErrors = ValidateDocument(request.Document);
        if (validationErrors.Count > 0)
        {
            return OperationResult.Failure<EconomicImportResult>(
                OperationErrorKind.Validation,
                string.Join(" | ", validationErrors));
        }

        var parsedRates = request.Document.ExchangeRates
            .Select(r => new ParsedExchangeRateSqlRow(
                r.BaseCurrency.Trim().ToUpperInvariant(),
                r.QuoteCurrency.Trim().ToUpperInvariant(),
                r.EffectiveDate,
                MoneyRounding.RoundRate(r.Rate),
                ExchangeRate.NormalizeRateType(r.RateType),
                string.IsNullOrWhiteSpace(r.SourceNote) ? null : r.SourceNote.Trim()))
            .ToList();

        var parsedIndices = request.Document.PriceIndices
            .Select(i => new ParsedPriceIndexSqlRow(
                PriceIndexRecord.ParseIndexType(i.IndexType),
                i.PeriodYear,
                i.PeriodMonth,
                MoneyRounding.RoundRate(i.IndexValue),
                MoneyRounding.RoundPercentage(i.MonthlyVariationPercent),
                i.Source.Trim()))
            .ToList();

        return await ApplyImportRowsAsync(
            scopeResolution.Value,
            parsedRates,
            parsedIndices,
            request.DryRun,
            "JSON",
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<EconomicImportResult>> ImportSqlBatchAsync(
        EconomicImportSqlRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var scopeResolution = ResolveWriteScope(request.Scope);
        if (!scopeResolution.IsSuccess)
        {
            return OperationResult.Failure<EconomicImportResult>(scopeResolution.ErrorKind, scopeResolution.ErrorMessage!);
        }

        var parsed = EconomicSqlBatchParser.Parse(request.SqlScript);
        if (parsed.Errors.Count > 0)
        {
            return OperationResult.Failure<EconomicImportResult>(
                OperationErrorKind.Validation,
                string.Join(" | ", parsed.Errors));
        }

        return await ApplyImportRowsAsync(
            scopeResolution.Value,
            parsed.ExchangeRates,
            parsed.PriceIndices,
            request.DryRun,
            "SQL_BATCH",
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<OperationResult<EconomicImportResult>> ApplyImportRowsAsync(
        Guid? targetTenantId,
        IReadOnlyList<ParsedExchangeRateSqlRow> rates,
        IReadOnlyList<ParsedPriceIndexSqlRow> indices,
        bool dryRun,
        string channel,
        CancellationToken cancellationToken)
    {
        var changes = new List<EconomicImportDiffEntry>();
        var created = 0;
        var updated = 0;
        var unchanged = 0;
        var nowUtc = DateTimeOffset.UtcNow;

        async Task ProcessAsync(CancellationToken ct)
        {
            foreach (var fx in rates)
            {
                var key = $"{fx.BaseCurrency}/{fx.QuoteCurrency} {fx.RateType} {fx.EffectiveDate:yyyy-MM-dd}";
                var existing = await repository.FindExchangeRateAsync(
                    targetTenantId,
                    fx.BaseCurrency,
                    fx.QuoteCurrency,
                    fx.EffectiveDate,
                    fx.RateType,
                    ct).ConfigureAwait(false);

                if (existing is null)
                {
                    created++;
                    changes.Add(new EconomicImportDiffEntry("EXCHANGE_RATE", key, "CREATE", null, fx.Rate, fx.SourceNote ?? "Alta TC"));
                    if (!dryRun)
                    {
                        var entity = ExchangeRate.Create(
                            targetTenantId,
                            fx.BaseCurrency,
                            fx.QuoteCurrency,
                            fx.EffectiveDate,
                            fx.Rate,
                            fx.RateType,
                            fx.SourceNote,
                            nowUtc);
                        await repository.AddExchangeRateAsync(entity, ct).ConfigureAwait(false);
                    }
                }
                else if (existing.Rate != fx.Rate || !string.Equals(existing.SourceNote, fx.SourceNote, StringComparison.Ordinal))
                {
                    updated++;
                    changes.Add(new EconomicImportDiffEntry("EXCHANGE_RATE", key, "UPDATE", existing.Rate, fx.Rate, fx.SourceNote ?? "Actualización TC"));
                    if (!dryRun)
                    {
                        existing.Update(fx.Rate, fx.SourceNote, nowUtc);
                    }
                }
                else
                {
                    unchanged++;
                }
            }

            foreach (var idx in indices)
            {
                var key = string.Create(CultureInfo.InvariantCulture, $"{idx.IndexType} {idx.PeriodYear:D4}-{idx.PeriodMonth:D2}");
                var existing = await repository.FindPriceIndexAsync(
                    targetTenantId,
                    idx.IndexType,
                    idx.PeriodYear,
                    idx.PeriodMonth,
                    ct).ConfigureAwait(false);

                if (existing is null)
                {
                    created++;
                    changes.Add(new EconomicImportDiffEntry("PRICE_INDEX", key, "CREATE", null, idx.IndexValue, $"{idx.Source} ({idx.MonthlyVariationPercent:F4}%)"));
                    if (!dryRun)
                    {
                        var entity = PriceIndexRecord.Create(
                            targetTenantId,
                            idx.IndexType,
                            idx.PeriodYear,
                            idx.PeriodMonth,
                            idx.IndexValue,
                            idx.MonthlyVariationPercent,
                            idx.Source,
                            nowUtc);
                        await repository.AddPriceIndexAsync(entity, ct).ConfigureAwait(false);
                    }
                }
                else if (existing.IndexValue != idx.IndexValue
                    || existing.MonthlyVariationPercent != idx.MonthlyVariationPercent
                    || !string.Equals(existing.Source, idx.Source, StringComparison.Ordinal))
                {
                    updated++;
                    changes.Add(new EconomicImportDiffEntry("PRICE_INDEX", key, "UPDATE", existing.IndexValue, idx.IndexValue, $"{idx.Source} ({idx.MonthlyVariationPercent:F4}%)"));
                    if (!dryRun)
                    {
                        existing.Update(idx.IndexValue, idx.MonthlyVariationPercent, idx.Source, nowUtc);
                    }
                }
                else
                {
                    unchanged++;
                }
            }

            if (!dryRun && (created > 0 || updated > 0))
            {
                await repository.AddAuditLogAsync(
                    AuditLog.Create(
                        targetTenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        $"ECONOMICS_IMPORT_{channel}",
                        "EconomicsTransfer",
                        targetTenantId?.ToString() ?? "GLOBAL",
                        $"Importación {channel}: {created} creados, {updated} actualizados, {unchanged} sin cambios.",
                        nowUtc),
                    ct).ConfigureAwait(false);
                await repository.SaveChangesAsync(ct).ConfigureAwait(false);
            }
        }

        try
        {
            if (dryRun)
            {
                await ProcessAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await repository.ExecuteInTransactionAsync(ProcessAsync, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<EconomicImportResult>(OperationErrorKind.Validation, ex.Message);
        }

        return OperationResult.Success(new EconomicImportResult(
            !dryRun,
            created,
            updated,
            unchanged,
            changes));
    }

    private static List<string> ValidateDocument(EconomicExportDocument? doc)
    {
        var errors = new List<string>();
        if (doc is null)
        {
            errors.Add("El documento JSON es obligatorio.");
            return errors;
        }

        if (!string.Equals(doc.SchemaVersion, SupportedSchemaVersion, StringComparison.Ordinal))
        {
            errors.Add($"Versión de esquema no soportada: '{doc.SchemaVersion}'. Use '{SupportedSchemaVersion}'.");
        }

        if (doc.ExchangeRates is null || doc.PriceIndices is null)
        {
            errors.Add("Las colecciones exchangeRates y priceIndices son obligatorias.");
            return errors;
        }

        foreach (var fx in doc.ExchangeRates)
        {
            if (string.IsNullOrWhiteSpace(fx.BaseCurrency) || fx.BaseCurrency.Trim().Length != 3
                || string.IsNullOrWhiteSpace(fx.QuoteCurrency) || fx.QuoteCurrency.Trim().Length != 3
                || string.Equals(fx.BaseCurrency.Trim(), fx.QuoteCurrency.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Par de monedas inválido: {fx.BaseCurrency}/{fx.QuoteCurrency}.");
            }

            if (fx.EffectiveDate == default)
            {
                errors.Add("Todos los tipos de cambio deben incluir effectiveDate (YYYY-MM-DD).");
            }

            if (fx.Rate <= 0m)
            {
                errors.Add($"Tipo de cambio inválido para {fx.EffectiveDate:yyyy-MM-dd}: debe ser mayor a cero.");
            }

            if (string.IsNullOrWhiteSpace(fx.RateType))
            {
                errors.Add($"Tipo de cotización obligatorio para fecha {fx.EffectiveDate:yyyy-MM-dd}.");
            }
        }

        foreach (var idx in doc.PriceIndices)
        {
            if (!string.Equals(idx.IndexType, "IPC", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(idx.IndexType, "ICC", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Tipo de índice no válido: '{idx.IndexType}'.");
            }

            if (idx.PeriodYear < 1990 || idx.PeriodYear > 2100 || idx.PeriodMonth < 1 || idx.PeriodMonth > 12)
            {
                errors.Add($"Período inválido: {idx.PeriodYear}-{idx.PeriodMonth}.");
            }

            if (idx.IndexValue <= 0m)
            {
                errors.Add($"Valor de índice inválido para {idx.IndexType} {idx.PeriodYear}-{idx.PeriodMonth:D2}.");
            }

            if (string.IsNullOrWhiteSpace(idx.Source))
            {
                errors.Add($"Fuente obligatoria para {idx.IndexType} {idx.PeriodYear}-{idx.PeriodMonth:D2}.");
            }
        }

        return errors;
    }

    private (Guid? TenantId, bool IncludeGlobal, string ScopeName) ResolveExportScope(string? scope)
    {
        var normalized = scope?.Trim().ToLowerInvariant();
        if (string.Equals(normalized, "global", StringComparison.Ordinal))
        {
            return (null, true, "GLOBAL");
        }

        if (string.Equals(normalized, "tenant", StringComparison.Ordinal) && tenantContext.TenantId.HasValue)
        {
            return (tenantContext.TenantId.Value, false, "TENANT");
        }

        return (tenantContext.TenantId, true, tenantContext.TenantId.HasValue ? "ALL" : "GLOBAL");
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
                    "Solo un Administrador puede importar datos económicos en el ámbito Global.");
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

    private static string EscapeSql(string value) =>
        value.Trim().Replace("'", "''", StringComparison.Ordinal);
}

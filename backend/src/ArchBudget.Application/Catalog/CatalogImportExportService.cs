using ArchBudget.Application.Common;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Catalog;

public sealed class CatalogImportExportService(
    ICatalogRepository repository,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<CatalogExportDocument>> ExportJsonAsync(
        string? scope,
        CancellationToken cancellationToken)
    {
        var (scopeTenantId, includeGlobal, scopeName) = ResolveExportScope(scope);

        var resources = await repository.GetResourcesAsync(scopeTenantId, includeGlobal, null, null, cancellationToken)
            .ConfigureAwait(false);
        var templates = await repository.GetTemplatesAsync(scopeTenantId, includeGlobal, cancellationToken)
            .ConfigureAwait(false);

        var resourceEntries = resources
            .OrderBy(r => r.Code, StringComparer.Ordinal)
            .Select(r => new CatalogExportResourceEntry(
                r.Code,
                r.Type.ToString(),
                r.Name,
                r.Unit,
                r.CurrencyCode,
                r.UnitPrice,
                r.EffectiveDate))
            .ToList();

        var templateEntries = new List<CatalogExportTemplateEntry>();
        foreach (var summary in templates.OrderBy(t => t.Typology).ThenBy(t => t.Code, StringComparer.Ordinal))
        {
            var tree = await repository.GetTemplateWithTreeAsync(summary.Id, cancellationToken).ConfigureAwait(false);
            if (tree is null)
            {
                continue;
            }

            templateEntries.Add(new CatalogExportTemplateEntry(
                tree.Typology.ToString().ToUpperInvariant(),
                tree.Code,
                tree.Name,
                tree.Description,
                tree.Chapters
                    .OrderBy(c => c.SortOrder)
                    .ThenBy(c => c.Code, StringComparer.Ordinal)
                    .Select(c => new CatalogExportChapterEntry(
                        c.Code,
                        c.Name,
                        c.Description,
                        c.SortOrder,
                        c.SubChapters
                            .OrderBy(s => s.SortOrder)
                            .ThenBy(s => s.Code, StringComparer.Ordinal)
                            .Select(s => new CatalogExportSubChapterEntry(
                                s.Code,
                                s.Name,
                                s.Description,
                                s.SortOrder,
                                s.Items
                                    .OrderBy(i => i.SortOrder)
                                    .ThenBy(i => i.Code, StringComparer.Ordinal)
                                    .Select(i => new CatalogExportItemEntry(
                                        i.Code,
                                        i.Name,
                                        i.Unit,
                                        i.TechnicalDescription,
                                        i.SortOrder,
                                        i.ItemResources
                                            .Where(ir => ir.CatalogResource is not null)
                                            .OrderBy(ir => ir.CatalogResource!.Code, StringComparer.Ordinal)
                                            .Select(ir => new CatalogExportItemResourceEntry(
                                                ir.CatalogResource!.Code,
                                                ir.Yield,
                                                ir.WastePercentage))
                                            .ToList(),
                                        i.SourceReferenceCode,
                                        i.LaborTrade,
                                        i.CrewComposition,
                                        i.StandardLaborHoursPerUnit,
                                        i.LaborConditioningFactor,
                                        i.LaborConditioningNotes,
                                        i.RequiredEquipmentNotes))
                                    .ToList()))
                            .ToList()))
                    .ToList()));
        }

        return OperationResult.Success(new CatalogExportDocument(
            CatalogJsonSchemaValidator.SupportedSchemaVersion,
            DateTimeOffset.UtcNow,
            scopeName,
            resourceEntries,
            templateEntries));
    }

    public async Task<OperationResult<CatalogImportResult>> ImportJsonAsync(
        CatalogImportJsonRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var scopeResolution = ResolveWriteScope(request.Scope);
        if (!scopeResolution.IsSuccess)
        {
            return OperationResult.Failure<CatalogImportResult>(
                scopeResolution.ErrorKind,
                scopeResolution.ErrorMessage!);
        }

        var validationErrors = CatalogJsonSchemaValidator.Validate(request.Document);
        if (validationErrors.Count > 0)
        {
            return OperationResult.Failure<CatalogImportResult>(
                OperationErrorKind.Validation,
                string.Join(" | ", validationErrors));
        }

        var targetTenantId = scopeResolution.Value;
        var changes = new List<CatalogImportDiffEntry>();
        var created = 0;
        var updated = 0;
        var unchanged = 0;
        var nowUtc = DateTimeOffset.UtcNow;

        async Task ProcessImportAsync(CancellationToken ct)
        {
            var resourcesByCode = new Dictionary<string, CatalogResource>(StringComparer.Ordinal);

            foreach (var entry in request.Document.Resources)
            {
                var parsedType = Enum.Parse<ResourceType>(entry.Type.Trim(), ignoreCase: true);
                var validCode = AlphanumericCodeGenerator.ValidateResourceCode(entry.Code, parsedType);
                var roundedPrice = MoneyRounding.RoundAmount(entry.UnitPrice);
                var existing = await repository.GetResourceByCodeInScopeAsync(validCode, targetTenantId, ct)
                    .ConfigureAwait(false);

                if (existing is null)
                {
                    created++;
                    changes.Add(new CatalogImportDiffEntry(
                        "Resource",
                        validCode,
                        "CREATE",
                        $"{entry.Name.Trim()} ({entry.Unit.Trim()}, {entry.CurrencyCode.Trim().ToUpperInvariant()})",
                        null,
                        roundedPrice));

                    if (!request.DryRun)
                    {
                        var createdEntity = CatalogResource.Create(
                            targetTenantId,
                            validCode,
                            parsedType,
                            entry.Name,
                            entry.Unit,
                            entry.CurrencyCode,
                            roundedPrice,
                            entry.EffectiveDate,
                            nowUtc);
                        await repository.AddResourceAsync(createdEntity, ct).ConfigureAwait(false);
                        resourcesByCode[validCode] = createdEntity;
                    }
                }
                else
                {
                    resourcesByCode[validCode] = existing;
                    var hasChanges =
                        !string.Equals(existing.Name, entry.Name.Trim(), StringComparison.Ordinal)
                        || !string.Equals(existing.Unit, entry.Unit.Trim(), StringComparison.Ordinal)
                        || !string.Equals(existing.CurrencyCode, entry.CurrencyCode.Trim().ToUpperInvariant(), StringComparison.Ordinal)
                        || existing.UnitPrice != roundedPrice
                        || existing.EffectiveDate != entry.EffectiveDate;

                    if (hasChanges)
                    {
                        updated++;
                        changes.Add(new CatalogImportDiffEntry(
                            "Resource",
                            validCode,
                            "UPDATE",
                            $"{existing.CurrencyCode} {existing.UnitPrice:F4} -> {entry.CurrencyCode.Trim().ToUpperInvariant()} {roundedPrice:F4}",
                            existing.UnitPrice,
                            roundedPrice));

                        if (!request.DryRun)
                        {
                            existing.Update(
                                entry.Name,
                                entry.Unit,
                                entry.CurrencyCode,
                                roundedPrice,
                                entry.EffectiveDate,
                                nowUtc);
                        }
                    }
                    else
                    {
                        unchanged++;
                        changes.Add(new CatalogImportDiffEntry(
                            "Resource",
                            validCode,
                            "UNCHANGED",
                            "Sin cambios",
                            existing.UnitPrice,
                            roundedPrice));
                    }
                }
            }

            foreach (var templateEntry in request.Document.Templates ?? [])
            {
                var normalizedCode = templateEntry.Code.Trim().ToUpperInvariant();
                var typology = Enum.Parse<PresetTypology>(templateEntry.Typology.Trim(), ignoreCase: true);
                var existingTemplate = await repository.GetTemplateByCodeInScopeAsync(normalizedCode, targetTenantId, ct)
                    .ConfigureAwait(false);

                if (existingTemplate is null)
                {
                    created++;
                    changes.Add(new CatalogImportDiffEntry(
                        "Template",
                        normalizedCode,
                        "CREATE",
                        $"{templateEntry.Name.Trim()} ({templateEntry.Chapters.Count} rubros)",
                        null,
                        null));

                    if (!request.DryRun)
                    {
                        existingTemplate = CatalogTemplate.Create(
                            targetTenantId,
                            typology,
                            normalizedCode,
                            templateEntry.Name,
                            templateEntry.Description,
                            isSystemPreset: !targetTenantId.HasValue,
                            nowUtc);
                        await repository.AddTemplateAsync(existingTemplate, ct).ConfigureAwait(false);
                    }
                }
                else
                {
                    unchanged++;
                    changes.Add(new CatalogImportDiffEntry(
                        "Template",
                        normalizedCode,
                        "UNCHANGED",
                        "Plantilla existente",
                        null,
                        null));
                }

                if (!request.DryRun && existingTemplate is not null)
                {
                    var fullTemplate = await repository.GetTemplateWithTreeAsync(existingTemplate.Id, ct)
                        .ConfigureAwait(false) ?? existingTemplate;

                    foreach (var chapterEntry in templateEntry.Chapters)
                    {
                        var chapter = fullTemplate.Chapters.SingleOrDefault(
                            c => string.Equals(c.Code, chapterEntry.Code.Trim().ToUpperInvariant(), StringComparison.Ordinal));
                        if (chapter is null)
                        {
                            chapter = CatalogChapter.Create(
                                targetTenantId,
                                existingTemplate.Id,
                                chapterEntry.Code,
                                chapterEntry.Name,
                                chapterEntry.Description,
                                chapterEntry.SortOrder);
                            await repository.AddChapterAsync(chapter, ct).ConfigureAwait(false);
                        }

                        foreach (var subEntry in chapterEntry.SubChapters)
                        {
                            var sub = chapter.SubChapters.SingleOrDefault(
                                s => string.Equals(s.Code, subEntry.Code.Trim().ToUpperInvariant(), StringComparison.Ordinal));
                            if (sub is null)
                            {
                                sub = CatalogSubChapter.Create(
                                    targetTenantId,
                                    chapter.Id,
                                    chapter.Code,
                                    subEntry.Code,
                                    subEntry.Name,
                                    subEntry.Description,
                                    subEntry.SortOrder);
                                await repository.AddSubChapterAsync(sub, ct).ConfigureAwait(false);
                            }

                            foreach (var itemEntry in subEntry.Items)
                            {
                                var item = sub.Items.SingleOrDefault(
                                    i => string.Equals(i.Code, itemEntry.Code.Trim().ToUpperInvariant(), StringComparison.Ordinal));
                                if (item is null)
                                {
                                    item = CatalogItem.Create(
                                        targetTenantId,
                                        sub.Id,
                                        sub.Code,
                                        itemEntry.Code,
                                        itemEntry.Name,
                                        itemEntry.Unit,
                                        itemEntry.TechnicalDescription,
                                        itemEntry.SortOrder,
                                        itemEntry.SourceReferenceCode,
                                        itemEntry.LaborTrade,
                                        itemEntry.CrewComposition,
                                        itemEntry.StandardLaborHoursPerUnit ?? 0m,
                                        itemEntry.LaborConditioningFactor ?? CatalogItem.DefaultLaborConditioningFactor,
                                        itemEntry.LaborConditioningNotes,
                                        itemEntry.RequiredEquipmentNotes);
                                    await repository.AddItemAsync(item, ct).ConfigureAwait(false);
                                }
                                else
                                {
                                    item.Update(
                                        itemEntry.Name,
                                        itemEntry.Unit,
                                        itemEntry.TechnicalDescription,
                                        itemEntry.SortOrder,
                                        itemEntry.SourceReferenceCode,
                                        itemEntry.LaborTrade,
                                        itemEntry.CrewComposition,
                                        itemEntry.StandardLaborHoursPerUnit,
                                        itemEntry.LaborConditioningFactor,
                                        itemEntry.LaborConditioningNotes,
                                        itemEntry.RequiredEquipmentNotes);
                                }

                                foreach (var lineEntry in itemEntry.Resources ?? [])
                                {
                                    var codeKey = lineEntry.ResourceCode.Trim().ToUpperInvariant();
                                    if (!resourcesByCode.TryGetValue(codeKey, out var linkedResource))
                                    {
                                        linkedResource = await repository.GetResourceByCodeInScopeAsync(codeKey, targetTenantId, ct)
                                            .ConfigureAwait(false)
                                            ?? await repository.GetResourceByCodeInScopeAsync(codeKey, null, ct)
                                                .ConfigureAwait(false);
                                    }

                                    if (linkedResource is null)
                                    {
                                        throw new InvalidOperationException(
                                            $"El ítem '{item.Code}' referencia el insumo inexistente '{codeKey}'.");
                                    }

                                    var existingLine = await repository.GetItemResourceAsync(item.Id, linkedResource.Id, ct)
                                        .ConfigureAwait(false);
                                    if (existingLine is null)
                                    {
                                        await repository.AddItemResourceAsync(
                                            CatalogItemResource.Create(
                                                targetTenantId,
                                                item.Id,
                                                linkedResource.Id,
                                                lineEntry.Yield,
                                                lineEntry.WastePercentage),
                                            ct).ConfigureAwait(false);
                                    }
                                    else
                                    {
                                        existingLine.Update(lineEntry.Yield, lineEntry.WastePercentage);
                                    }
                                }
                            }
                        }
                    }

                    existingTemplate.Touch(nowUtc);
                }
            }

            if (!request.DryRun)
            {
                await repository.AddAuditLogAsync(
                    AuditLog.Create(
                        targetTenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "CATALOG_JSON_IMPORTED",
                        "Catalog",
                        targetTenantId?.ToString() ?? "GLOBAL",
                        $"Importación JSON v1.0 aplicada: +{created} creados, ~{updated} actualizados, ={unchanged} sin cambios.",
                        nowUtc),
                    ct).ConfigureAwait(false);
                await repository.SaveChangesAsync(ct).ConfigureAwait(false);
            }
        }

        try
        {
            if (request.DryRun)
            {
                await ProcessImportAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await repository.ExecuteInTransactionAsync(ProcessImportAsync, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (InvalidOperationException ex)
        {
            return OperationResult.Failure<CatalogImportResult>(OperationErrorKind.Validation, ex.Message);
        }

        return OperationResult.Success(new CatalogImportResult(
            CatalogJsonSchemaValidator.SupportedSchemaVersion,
            Applied: !request.DryRun,
            created,
            updated,
            unchanged,
            changes));
    }

    public async Task<OperationResult<string>> ExportSqlAsync(
        string? scope,
        CancellationToken cancellationToken)
    {
        var (scopeTenantId, includeGlobal, scopeName) = ResolveExportScope(scope);
        var resources = await repository.GetResourcesAsync(scopeTenantId, includeGlobal, null, null, cancellationToken)
            .ConfigureAwait(false);
        var templates = await repository.GetTemplatesWithTreesAsync(scopeTenantId, includeGlobal, null, cancellationToken)
            .ConfigureAwait(false);

        var items = templates
            .SelectMany(t => t.Chapters.SelectMany(c => c.SubChapters.SelectMany(s => s.Items.Select(i => (t.Code, i)))))
            .ToList();

        var script = CatalogSqlExporter.GenerateScript(resources, items, scopeName, DateTimeOffset.UtcNow);
        return OperationResult.Success(script);
    }

    public async Task<OperationResult<CatalogImportResult>> ImportSqlBatchAsync(
        CatalogImportSqlBatchRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var scopeResolution = ResolveWriteScope(request.Scope);
        if (!scopeResolution.IsSuccess)
        {
            return OperationResult.Failure<CatalogImportResult>(
                scopeResolution.ErrorKind,
                scopeResolution.ErrorMessage!);
        }

        var parsed = SafeCatalogSqlParser.Parse(request.SqlScript);
        if (!parsed.IsValid)
        {
            return OperationResult.Failure<CatalogImportResult>(
                OperationErrorKind.Validation,
                string.Join(" | ", parsed.Errors));
        }

        var targetTenantId = scopeResolution.Value;
        var changes = new List<CatalogImportDiffEntry>();
        var created = 0;
        var updated = 0;
        var unchanged = 0;
        var nowUtc = DateTimeOffset.UtcNow;

        async Task ApplySqlCommandsAsync(CancellationToken ct)
        {
            foreach (var command in parsed.Commands)
            {
                var existing = await repository.GetResourceByCodeInScopeAsync(command.Code, targetTenantId, ct)
                    .ConfigureAwait(false);

                if (command.Kind == SafeSqlCommandKind.UpdatePrice)
                {
                    if (existing is null)
                    {
                        throw new InvalidOperationException(
                            $"No se puede ejecutar UPDATE sobre el insumo '{command.Code}' porque no existe en el ámbito seleccionado.");
                    }

                    var targetCurrency = command.CurrencyCode ?? existing.CurrencyCode;
                    var hasChanges = existing.UnitPrice != command.UnitPrice
                        || existing.EffectiveDate != command.EffectiveDate
                        || !string.Equals(existing.CurrencyCode, targetCurrency, StringComparison.Ordinal);

                    if (hasChanges)
                    {
                        updated++;
                        changes.Add(new CatalogImportDiffEntry(
                            "Resource",
                            command.Code,
                            "UPDATE",
                            $"{existing.CurrencyCode} {existing.UnitPrice:F4} -> {targetCurrency} {command.UnitPrice:F4}",
                            existing.UnitPrice,
                            command.UnitPrice));

                        if (!request.DryRun)
                        {
                            existing.UpdatePrice(command.UnitPrice, command.EffectiveDate, command.CurrencyCode, nowUtc);
                        }
                    }
                    else
                    {
                        unchanged++;
                        changes.Add(new CatalogImportDiffEntry(
                            "Resource",
                            command.Code,
                            "UNCHANGED",
                            "Sin cambios",
                            existing.UnitPrice,
                            command.UnitPrice));
                    }
                }
                else
                {
                    if (existing is null)
                    {
                        created++;
                        changes.Add(new CatalogImportDiffEntry(
                            "Resource",
                            command.Code,
                            "CREATE",
                            $"{command.Name} ({command.Unit}, {command.CurrencyCode})",
                            null,
                            command.UnitPrice));

                        if (!request.DryRun)
                        {
                            await repository.AddResourceAsync(
                                CatalogResource.Create(
                                    targetTenantId,
                                    command.Code,
                                    command.Type!.Value,
                                    command.Name!,
                                    command.Unit!,
                                    command.CurrencyCode!,
                                    command.UnitPrice,
                                    command.EffectiveDate,
                                    nowUtc),
                                ct).ConfigureAwait(false);
                        }
                    }
                    else
                    {
                        var hasChanges =
                            !string.Equals(existing.Name, command.Name, StringComparison.Ordinal)
                            || !string.Equals(existing.Unit, command.Unit, StringComparison.Ordinal)
                            || !string.Equals(existing.CurrencyCode, command.CurrencyCode, StringComparison.Ordinal)
                            || existing.UnitPrice != command.UnitPrice
                            || existing.EffectiveDate != command.EffectiveDate;

                        if (hasChanges)
                        {
                            updated++;
                            changes.Add(new CatalogImportDiffEntry(
                                "Resource",
                                command.Code,
                                "UPDATE",
                                $"{existing.CurrencyCode} {existing.UnitPrice:F4} -> {command.CurrencyCode} {command.UnitPrice:F4}",
                                existing.UnitPrice,
                                command.UnitPrice));

                            if (!request.DryRun)
                            {
                                existing.Update(
                                    command.Name!,
                                    command.Unit!,
                                    command.CurrencyCode!,
                                    command.UnitPrice,
                                    command.EffectiveDate,
                                    nowUtc);
                            }
                        }
                        else
                        {
                            unchanged++;
                            changes.Add(new CatalogImportDiffEntry(
                                "Resource",
                                command.Code,
                                "UNCHANGED",
                                "Sin cambios",
                                existing.UnitPrice,
                                command.UnitPrice));
                        }
                    }
                }
            }

            foreach (var itemCommand in parsed.ItemCommands)
            {
                var matches = await repository.FindItemsByCodeInScopeAsync(
                    itemCommand.ItemCode,
                    itemCommand.TemplateCode,
                    targetTenantId,
                    ct).ConfigureAwait(false);

                if (matches.Count == 0)
                {
                    throw new InvalidOperationException(
                        $"No se encontró el ítem '{itemCommand.ItemCode}'{(itemCommand.TemplateCode is null ? string.Empty : $" en la plantilla '{itemCommand.TemplateCode}'")} para actualizar condicionantes de mano de obra.");
                }

                if (matches.Count > 1)
                {
                    throw new InvalidOperationException(
                        $"El código de ítem '{itemCommand.ItemCode}' coincide con múltiples plantillas; especifique el filtro por plantilla (t.code) en el script SQL.");
                }

                var existingItem = matches[0];
                var hasItemChanges =
                    !string.Equals(existingItem.SourceReferenceCode, itemCommand.SourceReferenceCode, StringComparison.Ordinal)
                    || !string.Equals(existingItem.LaborTrade, itemCommand.LaborTrade, StringComparison.Ordinal)
                    || !string.Equals(existingItem.CrewComposition, itemCommand.CrewComposition, StringComparison.Ordinal)
                    || existingItem.StandardLaborHoursPerUnit != itemCommand.StandardLaborHoursPerUnit
                    || existingItem.LaborConditioningFactor != itemCommand.LaborConditioningFactor
                    || !string.Equals(existingItem.LaborConditioningNotes, itemCommand.LaborConditioningNotes, StringComparison.Ordinal)
                    || !string.Equals(existingItem.RequiredEquipmentNotes, itemCommand.RequiredEquipmentNotes, StringComparison.Ordinal);

                var diffKey = itemCommand.TemplateCode is null
                    ? itemCommand.ItemCode
                    : $"{itemCommand.TemplateCode}:{itemCommand.ItemCode}";

                if (hasItemChanges)
                {
                    updated++;
                    changes.Add(new CatalogImportDiffEntry(
                        "Item",
                        diffKey,
                        "UPDATE",
                        $"{itemCommand.LaborTrade} | {itemCommand.StandardLaborHoursPerUnit:F6} hs x {itemCommand.LaborConditioningFactor:F6}",
                        null,
                        null));

                    if (!request.DryRun)
                    {
                        existingItem.Update(
                            existingItem.Name,
                            existingItem.Unit,
                            existingItem.TechnicalDescription,
                            existingItem.SortOrder,
                            itemCommand.SourceReferenceCode,
                            itemCommand.LaborTrade,
                            itemCommand.CrewComposition,
                            itemCommand.StandardLaborHoursPerUnit,
                            itemCommand.LaborConditioningFactor,
                            itemCommand.LaborConditioningNotes,
                            itemCommand.RequiredEquipmentNotes,
                            updateSourceReferenceCode: true);
                    }
                }
                else
                {
                    unchanged++;
                    changes.Add(new CatalogImportDiffEntry(
                        "Item",
                        diffKey,
                        "UNCHANGED",
                        "Sin cambios",
                        null,
                        null));
                }
            }

            if (!request.DryRun)
            {
                await repository.AddAuditLogAsync(
                    AuditLog.Create(
                        targetTenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "CATALOG_SQL_BATCH_IMPORTED",
                        nameof(CatalogResource),
                        targetTenantId?.ToString() ?? "GLOBAL",
                        $"Lote SQL seguro aplicado: +{created} creados, ~{updated} actualizados, ={unchanged} sin cambios.",
                        nowUtc),
                    ct).ConfigureAwait(false);
                await repository.SaveChangesAsync(ct).ConfigureAwait(false);
            }
        }

        try
        {
            if (request.DryRun)
            {
                await ApplySqlCommandsAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await repository.ExecuteInTransactionAsync(ApplySqlCommandsAsync, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (InvalidOperationException ex)
        {
            return OperationResult.Failure<CatalogImportResult>(OperationErrorKind.Validation, ex.Message);
        }

        return OperationResult.Success(new CatalogImportResult(
            CatalogJsonSchemaValidator.SupportedSchemaVersion,
            Applied: !request.DryRun,
            created,
            updated,
            unchanged,
            changes));
    }

    private (Guid? ScopeTenantId, bool IncludeGlobal, string ScopeName) ResolveExportScope(string? scope)
    {
        var normalized = scope?.Trim().ToLowerInvariant();
        if (string.Equals(normalized, "global", StringComparison.Ordinal))
        {
            return (null, true, "global");
        }

        if (string.Equals(normalized, "tenant", StringComparison.Ordinal) && tenantContext.TenantId.HasValue)
        {
            return (tenantContext.TenantId, false, "tenant");
        }

        return tenantContext.TenantId.HasValue
            ? (tenantContext.TenantId, true, "combined")
            : (null, true, "global");
    }

    private OperationResult<Guid?> ResolveWriteScope(string? requestedScope)
    {
        var normalized = requestedScope?.Trim().ToLowerInvariant();
        if (string.Equals(normalized, "global", StringComparison.Ordinal))
        {
            return tenantContext.IsPlatformAdmin
                ? OperationResult.Success<Guid?>(null)
                : OperationResult.Failure<Guid?>(
                    OperationErrorKind.Forbidden,
                    "Solo un Administrador puede importar en la Biblioteca Maestra Global.");
        }

        if (tenantContext.IsPlatformAdmin && !tenantContext.TenantId.HasValue)
        {
            return OperationResult.Success<Guid?>(null);
        }

        if (!tenantContext.TenantId.HasValue)
        {
            return OperationResult.Failure<Guid?>(
                OperationErrorKind.Forbidden,
                "No existe un estudio (Tenant) asociado a la sesión actual.");
        }

        return OperationResult.Success<Guid?>(tenantContext.TenantId.Value);
    }
}

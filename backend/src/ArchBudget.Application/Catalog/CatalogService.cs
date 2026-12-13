using ArchBudget.Application.Common;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Application.Catalog;

public sealed class CatalogService(
    ICatalogRepository repository,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<IReadOnlyList<CatalogTemplateSummaryDto>>> GetTemplatesAsync(
        string? scopeFilter,
        CancellationToken cancellationToken)
    {
        var (scopeTenantId, includeGlobal) = ResolveReadScope(scopeFilter);
        var templates = await repository.GetTemplatesAsync(scopeTenantId, includeGlobal, cancellationToken)
            .ConfigureAwait(false);

        var summaries = templates
            .OrderBy(t => t.TenantId.HasValue ? 1 : 0)
            .ThenBy(t => t.Typology)
            .ThenBy(t => t.Code, StringComparer.Ordinal)
            .Select(t => new CatalogTemplateSummaryDto(
                t.Id,
                t.TenantId,
                t.TenantId.HasValue ? "tenant" : "global",
                t.Typology.ToString().ToUpperInvariant(),
                t.Code,
                t.Name,
                t.Description,
                t.IsSystemPreset,
                t.Chapters.Count,
                t.Chapters.Sum(c => c.SubChapters.Sum(sc => sc.Items.Count))))
            .ToList();

        return OperationResult.Success<IReadOnlyList<CatalogTemplateSummaryDto>>(summaries);
    }

    public async Task<OperationResult<CatalogTemplateTreeDto>> GetTemplateTreeAsync(
        Guid templateId,
        string? search,
        CancellationToken cancellationToken)
    {
        var template = await repository.GetTemplateWithTreeAsync(templateId, cancellationToken)
            .ConfigureAwait(false);

        if (template is null)
        {
            return OperationResult.Failure<CatalogTemplateTreeDto>(
                OperationErrorKind.NotFound,
                "Plantilla de catálogo no encontrada.");
        }

        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var chapters = new List<CatalogChapterDto>();

        foreach (var chapter in template.Chapters.OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal))
        {
            var chapterMatches = Matches(normalizedSearch, chapter.Code, chapter.Name, chapter.Description);
            var subChapters = new List<CatalogSubChapterDto>();

            foreach (var sub in chapter.SubChapters.OrderBy(s => s.SortOrder).ThenBy(s => s.Code, StringComparer.Ordinal))
            {
                var subMatches = chapterMatches || Matches(normalizedSearch, sub.Code, sub.Name, sub.Description);
                var items = new List<CatalogItemDto>();

                foreach (var item in sub.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Code, StringComparer.Ordinal))
                {
                    var itemResources = item.ItemResources
                        .Where(ir => ir.CatalogResource is not null)
                        .OrderBy(ir => ir.CatalogResource!.Code, StringComparer.Ordinal)
                        .Select(MapItemResource)
                        .ToList();

                    var itemMatches = subMatches
                        || Matches(normalizedSearch, item.Code, item.Name, item.TechnicalDescription)
                        || Matches(normalizedSearch, item.SourceReferenceCode, item.LaborTrade, item.CrewComposition)
                        || itemResources.Any(r => Matches(normalizedSearch, r.ResourceCode, r.ResourceName, null));

                    if (normalizedSearch is null || itemMatches)
                    {
                        items.Add(MapCatalogItem(item, itemResources));
                    }
                }

                if (normalizedSearch is null || subMatches || items.Count > 0)
                {
                    subChapters.Add(new CatalogSubChapterDto(
                        sub.Id,
                        sub.ChapterId,
                        sub.TenantId,
                        sub.Code,
                        sub.Name,
                        sub.Description,
                        sub.SortOrder,
                        items));
                }
            }

            if (normalizedSearch is null || chapterMatches || subChapters.Count > 0)
            {
                chapters.Add(new CatalogChapterDto(
                    chapter.Id,
                    chapter.TemplateId,
                    chapter.TenantId,
                    chapter.Code,
                    chapter.Name,
                    chapter.Description,
                    chapter.SortOrder,
                    subChapters));
            }
        }

        return OperationResult.Success(new CatalogTemplateTreeDto(
            template.Id,
            template.TenantId,
            template.TenantId.HasValue ? "tenant" : "global",
            template.Typology.ToString().ToUpperInvariant(),
            template.Code,
            template.Name,
            template.Description,
            template.IsSystemPreset,
            chapters));
    }

    public async Task<OperationResult<IReadOnlyList<CatalogResourceDto>>> GetResourcesAsync(
        string? scopeFilter,
        string? typeFilter,
        string? search,
        CancellationToken cancellationToken)
    {
        ResourceType? parsedType = null;
        if (!string.IsNullOrWhiteSpace(typeFilter))
        {
            if (!Enum.TryParse<ResourceType>(typeFilter.Trim(), ignoreCase: true, out var type)
                || !Enum.IsDefined(type))
            {
                return OperationResult.Failure<IReadOnlyList<CatalogResourceDto>>(
                    OperationErrorKind.Validation,
                    "Tipo de insumo inválido (Material, Labor, Equipment, Subcontract).");
            }

            parsedType = type;
        }

        var (scopeTenantId, includeGlobal) = ResolveReadScope(scopeFilter);
        var resources = await repository.GetResourcesAsync(scopeTenantId, includeGlobal, parsedType, search, cancellationToken)
            .ConfigureAwait(false);

        var items = resources
            .OrderBy(r => r.Code, StringComparer.Ordinal)
            .ThenBy(r => r.TenantId.HasValue ? 1 : 0)
            .Select(MapResource)
            .ToList();

        return OperationResult.Success<IReadOnlyList<CatalogResourceDto>>(items);
    }

    public async Task<OperationResult<CatalogChapterDto>> CreateChapterAsync(
        CreateChapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var template = await repository.GetTemplateWithTreeAsync(request.TemplateId, cancellationToken)
            .ConfigureAwait(false);
        if (template is null)
        {
            return OperationResult.Failure<CatalogChapterDto>(
                OperationErrorKind.NotFound,
                "Plantilla de catálogo no encontrada.");
        }

        if (!CanMutateScope(template.TenantId))
        {
            return ForbiddenScope<CatalogChapterDto>();
        }

        var existingCodes = await repository.GetChapterCodesByTemplateAsync(template.Id, cancellationToken)
            .ConfigureAwait(false);

        string resolvedCode;
        try
        {
            resolvedCode = string.IsNullOrWhiteSpace(request.Code)
                ? AlphanumericCodeGenerator.NextChapterCode(existingCodes)
                : AlphanumericCode.Create(request.Code, AlphanumericCodeLevel.Category).Value;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<CatalogChapterDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (existingCodes.Contains(resolvedCode, StringComparer.Ordinal))
        {
            return OperationResult.Failure<CatalogChapterDto>(
                OperationErrorKind.Conflict,
                $"Ya existe el rubro '{resolvedCode}' en esta plantilla.");
        }

        CatalogChapter chapter;
        try
        {
            chapter = CatalogChapter.Create(
                template.TenantId,
                template.Id,
                resolvedCode,
                request.Name,
                request.Description,
                request.SortOrder > 0 ? request.SortOrder : existingCodes.Count + 1);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CatalogChapterDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.AddChapterAsync(chapter, cancellationToken).ConfigureAwait(false);
        await repository.AddAuditLogAsync(
            AuditLog.Create(
                template.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "CATALOG_CHAPTER_CREATED",
                nameof(CatalogChapter),
                chapter.Id.ToString(),
                $"Alta de rubro {chapter.Code} - {chapter.Name}.",
                DateTimeOffset.UtcNow),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(new CatalogChapterDto(
            chapter.Id,
            chapter.TemplateId,
            chapter.TenantId,
            chapter.Code,
            chapter.Name,
            chapter.Description,
            chapter.SortOrder,
            []));
    }

    public async Task<OperationResult<CatalogChapterDto>> UpdateChapterAsync(
        Guid chapterId,
        UpdateChapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var chapter = await repository.GetChapterByIdAsync(chapterId, cancellationToken).ConfigureAwait(false);
        if (chapter is null)
        {
            return OperationResult.Failure<CatalogChapterDto>(OperationErrorKind.NotFound, "Rubro no encontrado.");
        }

        if (!CanMutateScope(chapter.TenantId))
        {
            return ForbiddenScope<CatalogChapterDto>();
        }

        try
        {
            chapter.Update(request.Name, request.Description, request.SortOrder);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CatalogChapterDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.AddAuditLogAsync(
            AuditLog.Create(
                chapter.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "CATALOG_CHAPTER_UPDATED",
                nameof(CatalogChapter),
                chapter.Id.ToString(),
                $"Actualización de rubro {chapter.Code} - {chapter.Name}.",
                DateTimeOffset.UtcNow),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(new CatalogChapterDto(
            chapter.Id,
            chapter.TemplateId,
            chapter.TenantId,
            chapter.Code,
            chapter.Name,
            chapter.Description,
            chapter.SortOrder,
            []));
    }

    public async Task<OperationResult<CatalogSubChapterDto>> CreateSubChapterAsync(
        CreateSubChapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var chapter = await repository.GetChapterByIdAsync(request.ChapterId, cancellationToken).ConfigureAwait(false);
        if (chapter is null)
        {
            return OperationResult.Failure<CatalogSubChapterDto>(OperationErrorKind.NotFound, "Rubro padre no encontrado.");
        }

        if (!CanMutateScope(chapter.TenantId))
        {
            return ForbiddenScope<CatalogSubChapterDto>();
        }

        var existingCodes = await repository.GetSubChapterCodesByChapterAsync(chapter.Id, cancellationToken)
            .ConfigureAwait(false);

        string resolvedCode;
        try
        {
            resolvedCode = string.IsNullOrWhiteSpace(request.Code)
                ? AlphanumericCodeGenerator.NextSubChapterCode(chapter.Code, existingCodes)
                : AlphanumericCodeGenerator.ValidateSubChapterCode(request.Code, chapter.Code);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<CatalogSubChapterDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (existingCodes.Contains(resolvedCode, StringComparer.Ordinal))
        {
            return OperationResult.Failure<CatalogSubChapterDto>(
                OperationErrorKind.Conflict,
                $"Ya existe el subrubro '{resolvedCode}' en el rubro '{chapter.Code}'.");
        }

        CatalogSubChapter subChapter;
        try
        {
            subChapter = CatalogSubChapter.Create(
                chapter.TenantId,
                chapter.Id,
                chapter.Code,
                resolvedCode,
                request.Name,
                request.Description,
                request.SortOrder > 0 ? request.SortOrder : existingCodes.Count + 1);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CatalogSubChapterDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.AddSubChapterAsync(subChapter, cancellationToken).ConfigureAwait(false);
        await repository.AddAuditLogAsync(
            AuditLog.Create(
                chapter.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "CATALOG_SUBCHAPTER_CREATED",
                nameof(CatalogSubChapter),
                subChapter.Id.ToString(),
                $"Alta de subrubro {subChapter.Code} - {subChapter.Name}.",
                DateTimeOffset.UtcNow),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(new CatalogSubChapterDto(
            subChapter.Id,
            subChapter.ChapterId,
            subChapter.TenantId,
            subChapter.Code,
            subChapter.Name,
            subChapter.Description,
            subChapter.SortOrder,
            []));
    }

    public async Task<OperationResult<CatalogSubChapterDto>> UpdateSubChapterAsync(
        Guid subChapterId,
        UpdateSubChapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var subChapter = await repository.GetSubChapterByIdAsync(subChapterId, cancellationToken).ConfigureAwait(false);
        if (subChapter is null)
        {
            return OperationResult.Failure<CatalogSubChapterDto>(OperationErrorKind.NotFound, "Subrubro no encontrado.");
        }

        if (!CanMutateScope(subChapter.TenantId))
        {
            return ForbiddenScope<CatalogSubChapterDto>();
        }

        try
        {
            subChapter.Update(request.Name, request.Description, request.SortOrder);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CatalogSubChapterDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(new CatalogSubChapterDto(
            subChapter.Id,
            subChapter.ChapterId,
            subChapter.TenantId,
            subChapter.Code,
            subChapter.Name,
            subChapter.Description,
            subChapter.SortOrder,
            []));
    }

    public async Task<OperationResult<CatalogItemDto>> CreateItemAsync(
        CreateCatalogItemRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var subChapter = await repository.GetSubChapterByIdAsync(request.SubChapterId, cancellationToken)
            .ConfigureAwait(false);
        if (subChapter is null)
        {
            return OperationResult.Failure<CatalogItemDto>(OperationErrorKind.NotFound, "Subrubro padre no encontrado.");
        }

        if (!CanMutateScope(subChapter.TenantId))
        {
            return ForbiddenScope<CatalogItemDto>();
        }

        var existingCodes = await repository.GetItemCodesBySubChapterAsync(subChapter.Id, cancellationToken)
            .ConfigureAwait(false);

        string resolvedCode;
        try
        {
            resolvedCode = string.IsNullOrWhiteSpace(request.Code)
                ? AlphanumericCodeGenerator.NextItemCode(subChapter.Code, existingCodes)
                : AlphanumericCodeGenerator.ValidateItemCode(request.Code, subChapter.Code);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<CatalogItemDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (existingCodes.Contains(resolvedCode, StringComparer.Ordinal))
        {
            return OperationResult.Failure<CatalogItemDto>(
                OperationErrorKind.Conflict,
                $"Ya existe el ítem '{resolvedCode}' en el subrubro '{subChapter.Code}'.");
        }

        CatalogItem item;
        try
        {
            item = CatalogItem.Create(
                subChapter.TenantId,
                subChapter.Id,
                subChapter.Code,
                resolvedCode,
                request.Name,
                request.Unit,
                request.TechnicalDescription,
                request.SortOrder > 0 ? request.SortOrder : existingCodes.Count + 1,
                request.SourceReferenceCode,
                request.LaborTrade,
                request.CrewComposition,
                request.StandardLaborHoursPerUnit ?? 0m,
                request.LaborConditioningFactor ?? CatalogItem.DefaultLaborConditioningFactor,
                request.LaborConditioningNotes,
                request.RequiredEquipmentNotes);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CatalogItemDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.AddItemAsync(item, cancellationToken).ConfigureAwait(false);
        await repository.AddAuditLogAsync(
            AuditLog.Create(
                subChapter.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "CATALOG_ITEM_CREATED",
                nameof(CatalogItem),
                item.Id.ToString(),
                $"Alta de ítem {item.Code} - {item.Name} ({item.Unit}).",
                DateTimeOffset.UtcNow),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapCatalogItem(item, []));
    }

    public async Task<OperationResult<CatalogItemDto>> UpdateItemAsync(
        Guid itemId,
        UpdateCatalogItemRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var item = await repository.GetItemByIdAsync(itemId, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return OperationResult.Failure<CatalogItemDto>(OperationErrorKind.NotFound, "Ítem no encontrado.");
        }

        if (!CanMutateScope(item.TenantId))
        {
            return ForbiddenScope<CatalogItemDto>();
        }

        try
        {
            item.Update(
                request.Name,
                request.Unit,
                request.TechnicalDescription,
                request.SortOrder,
                request.SourceReferenceCode,
                request.LaborTrade,
                request.CrewComposition,
                request.StandardLaborHoursPerUnit,
                request.LaborConditioningFactor,
                request.LaborConditioningNotes,
                request.RequiredEquipmentNotes);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CatalogItemDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var mappedResources = item.ItemResources
            .Where(ir => ir.CatalogResource is not null)
            .Select(MapItemResource)
            .ToList();

        return OperationResult.Success(MapCatalogItem(item, mappedResources));
    }

    public async Task<OperationResult<CatalogItemResourceDto>> UpsertItemResourceAsync(
        Guid itemId,
        UpsertItemResourceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var item = await repository.GetItemByIdAsync(itemId, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return OperationResult.Failure<CatalogItemResourceDto>(OperationErrorKind.NotFound, "Ítem no encontrado.");
        }

        if (!CanMutateScope(item.TenantId))
        {
            return ForbiddenScope<CatalogItemResourceDto>();
        }

        var resource = await repository.GetResourceByIdAsync(request.CatalogResourceId, cancellationToken)
            .ConfigureAwait(false);
        if (resource is null)
        {
            return OperationResult.Failure<CatalogItemResourceDto>(OperationErrorKind.NotFound, "Insumo no encontrado.");
        }

        var existing = await repository.GetItemResourceAsync(item.Id, resource.Id, cancellationToken)
            .ConfigureAwait(false);

        CatalogItemResource line;
        try
        {
            if (existing is not null)
            {
                existing.Update(request.Yield, request.WastePercentage);
                line = existing;
            }
            else
            {
                line = CatalogItemResource.Create(
                    item.TenantId,
                    item.Id,
                    resource.Id,
                    request.Yield,
                    request.WastePercentage);
                await repository.AddItemResourceAsync(line, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CatalogItemResourceDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(new CatalogItemResourceDto(
            line.Id,
            resource.Id,
            resource.Code,
            resource.Type.ToString(),
            resource.Name,
            resource.Unit,
            resource.CurrencyCode,
            resource.UnitPrice,
            line.Yield,
            line.WastePercentage,
            line.CalculateDirectCost(resource.UnitPrice)));
    }

    public async Task<OperationResult<bool>> DeleteItemResourceAsync(
        Guid itemId,
        Guid itemResourceId,
        CancellationToken cancellationToken)
    {
        var item = await repository.GetItemByIdAsync(itemId, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return OperationResult.Failure<bool>(OperationErrorKind.NotFound, "Ítem no encontrado.");
        }

        if (!CanMutateScope(item.TenantId))
        {
            return ForbiddenScope<bool>();
        }

        var line = await repository.GetItemResourceByIdAsync(itemResourceId, cancellationToken).ConfigureAwait(false);
        if (line is null || line.CatalogItemId != item.Id)
        {
            return OperationResult.Failure<bool>(OperationErrorKind.NotFound, "Insumo del APU no encontrado.");
        }

        repository.RemoveItemResource(line);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(true);
    }

    public async Task<OperationResult<CatalogResourceDto>> CreateResourceAsync(
        CreateResourceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var scopeResolution = ResolveWriteScope(request.Scope);
        if (!scopeResolution.IsSuccess)
        {
            return OperationResult.Failure<CatalogResourceDto>(
                scopeResolution.ErrorKind,
                scopeResolution.ErrorMessage!);
        }

        if (!Enum.TryParse<ResourceType>(request.Type?.Trim(), ignoreCase: true, out var parsedType)
            || !Enum.IsDefined(parsedType))
        {
            return OperationResult.Failure<CatalogResourceDto>(
                OperationErrorKind.Validation,
                "Tipo de insumo inválido (Material, Labor, Equipment, Subcontract).");
        }

        var targetTenantId = scopeResolution.Value;
        var existingCodes = await repository.GetResourceCodesInScopeAsync(targetTenantId, cancellationToken)
            .ConfigureAwait(false);

        string resolvedCode;
        try
        {
            resolvedCode = string.IsNullOrWhiteSpace(request.Code)
                ? AlphanumericCodeGenerator.NextResourceCode(parsedType, existingCodes)
                : AlphanumericCodeGenerator.ValidateResourceCode(request.Code, parsedType);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<CatalogResourceDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (existingCodes.Contains(resolvedCode, StringComparer.Ordinal))
        {
            return OperationResult.Failure<CatalogResourceDto>(
                OperationErrorKind.Conflict,
                $"Ya existe el insumo '{resolvedCode}' en este ámbito.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        CatalogResource resource;
        try
        {
            var effectiveDate = request.EffectiveDate == default
                ? DateOnly.FromDateTime(nowUtc.UtcDateTime)
                : request.EffectiveDate;

            resource = CatalogResource.Create(
                targetTenantId,
                resolvedCode,
                parsedType,
                request.Name,
                request.Unit,
                request.CurrencyCode,
                request.UnitPrice,
                effectiveDate,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CatalogResourceDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.AddResourceAsync(resource, cancellationToken).ConfigureAwait(false);
        await repository.AddAuditLogAsync(
            AuditLog.Create(
                targetTenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "CATALOG_RESOURCE_CREATED",
                nameof(CatalogResource),
                resource.Id.ToString(),
                $"Alta de insumo {resource.Code} - {resource.Name} ({resource.CurrencyCode} {resource.UnitPrice:F4}).",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapResource(resource));
    }

    public async Task<OperationResult<CatalogResourceDto>> UpdateResourceAsync(
        Guid resourceId,
        UpdateResourceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var resource = await repository.GetResourceByIdAsync(resourceId, cancellationToken).ConfigureAwait(false);
        if (resource is null)
        {
            return OperationResult.Failure<CatalogResourceDto>(OperationErrorKind.NotFound, "Insumo no encontrado.");
        }

        if (!CanMutateScope(resource.TenantId))
        {
            return ForbiddenScope<CatalogResourceDto>();
        }

        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            var effectiveDate = request.EffectiveDate == default
                ? DateOnly.FromDateTime(nowUtc.UtcDateTime)
                : request.EffectiveDate;

            resource.Update(
                request.Name,
                request.Unit,
                request.CurrencyCode,
                request.UnitPrice,
                effectiveDate,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CatalogResourceDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.AddAuditLogAsync(
            AuditLog.Create(
                resource.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "CATALOG_RESOURCE_UPDATED",
                nameof(CatalogResource),
                resource.Id.ToString(),
                $"Actualización de insumo {resource.Code} ({resource.CurrencyCode} {resource.UnitPrice:F4}).",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapResource(resource));
    }

    private (Guid? ScopeTenantId, bool IncludeGlobal) ResolveReadScope(string? scopeFilter)
    {
        var normalized = scopeFilter?.Trim().ToLowerInvariant();
        if (string.Equals(normalized, "global", StringComparison.Ordinal))
        {
            return (null, true);
        }

        if (string.Equals(normalized, "tenant", StringComparison.Ordinal))
        {
            return (tenantContext.TenantId, false);
        }

        return (tenantContext.TenantId, true);
    }

    private OperationResult<Guid?> ResolveWriteScope(string? requestedScope)
    {
        var normalized = requestedScope?.Trim().ToLowerInvariant();
        if (string.Equals(normalized, "global", StringComparison.Ordinal))
        {
            return tenantContext.IsPlatformAdmin
                ? OperationResult.Success<Guid?>(null)
                : ForbiddenScope<Guid?>();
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

    private bool CanMutateScope(Guid? entityTenantId)
    {
        if (!entityTenantId.HasValue)
        {
            return tenantContext.IsPlatformAdmin;
        }

        return tenantContext.IsPlatformAdmin || tenantContext.TenantId == entityTenantId;
    }

    private static OperationResult<T> ForbiddenScope<T>() =>
        OperationResult.Failure<T>(
            OperationErrorKind.Forbidden,
            "Solo un Administrador puede modificar la Biblioteca Maestra Global.");

    private static bool Matches(string? query, string? code, string? name, string? description)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return (code is not null && code.Contains(query, StringComparison.OrdinalIgnoreCase))
            || (name is not null && name.Contains(query, StringComparison.OrdinalIgnoreCase))
            || (description is not null && description.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private static CatalogItemDto MapCatalogItem(
        CatalogItem item,
        IReadOnlyList<CatalogItemResourceDto> resources) =>
        new(
            item.Id,
            item.SubChapterId,
            item.TenantId,
            item.Code,
            item.Name,
            item.Unit,
            item.TechnicalDescription,
            item.SortOrder,
            resources,
            item.SourceReferenceCode,
            item.LaborTrade,
            item.CrewComposition,
            item.StandardLaborHoursPerUnit,
            item.LaborConditioningFactor,
            item.EffectiveLaborHoursPerUnit,
            item.LaborConditioningNotes,
            item.RequiredEquipmentNotes);

    private static CatalogResourceDto MapResource(CatalogResource r) =>
        new(
            r.Id,
            r.TenantId,
            r.TenantId.HasValue ? "tenant" : "global",
            r.Code,
            r.Type.ToString(),
            r.Name,
            r.Unit,
            r.CurrencyCode,
            r.UnitPrice,
            r.EffectiveDate,
            r.UpdatedAtUtc);

    private static CatalogItemResourceDto MapItemResource(CatalogItemResource ir)
    {
        var resource = ir.CatalogResource!;
        return new CatalogItemResourceDto(
            ir.Id,
            resource.Id,
            resource.Code,
            resource.Type.ToString(),
            resource.Name,
            resource.Unit,
            resource.CurrencyCode,
            resource.UnitPrice,
            ir.Yield,
            ir.WastePercentage,
            ir.CalculateDirectCost(resource.UnitPrice));
    }
}

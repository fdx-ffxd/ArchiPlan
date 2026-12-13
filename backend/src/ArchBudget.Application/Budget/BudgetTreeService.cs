using ArchBudget.Application.Catalog;
using ArchBudget.Application.Common;
using ArchBudget.Application.Projects;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Application.Budget;

public sealed class BudgetTreeService(
    IProjectRepository projectRepository,
    ICatalogRepository catalogRepository,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<CalculatedBudgetTreeDto>> GetCalculatedTreeAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken,
        string? displayCurrency = null)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        try
        {
            var calculated = BudgetCalculationEngine.Calculate(version, displayCurrency);
            return OperationResult.Success(MapTree(calculated));
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> CreateChapterAsync(
        Guid projectId,
        Guid versionId,
        CreateProjectChapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var existingCodes = version.Chapters.Select(c => c.Code).ToList();
        string resolvedCode;
        try
        {
            resolvedCode = string.IsNullOrWhiteSpace(request.Code)
                ? AlphanumericCodeGenerator.NextChapterCode(existingCodes)
                : AlphanumericCode.Create(request.Code, AlphanumericCodeLevel.Category).Value;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (existingCodes.Contains(resolvedCode, StringComparer.Ordinal))
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.Conflict,
                $"Ya existe el rubro '{resolvedCode}' en la versión {version.VersionCode}.");
        }

        ProjectChapter chapter;
        try
        {
            chapter = ProjectChapter.Create(
                version.TenantId!.Value,
                version.Id,
                sourceCatalogChapterId: null,
                resolvedCode,
                request.Name,
                request.Description,
                request.SortOrder > 0 ? request.SortOrder : existingCodes.Count + 1);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteMutationAndRecalculateAsync(
            projectId,
            versionId,
            async ct => await projectRepository.AddProjectChaptersAsync([chapter], ct).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> UpdateChapterAsync(
        Guid projectId,
        Guid versionId,
        Guid chapterId,
        UpdateProjectChapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var chapter = version.Chapters.SingleOrDefault(c => c.Id == chapterId);
        if (chapter is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Rubro no encontrado.");
        }

        try
        {
            chapter.Update(request.Name, request.Description, request.SortOrder > 0 ? request.SortOrder : chapter.SortOrder);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteMutationAndRecalculateAsync(projectId, versionId, _ => Task.CompletedTask, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> DeleteChapterAsync(
        Guid projectId,
        Guid versionId,
        Guid chapterId,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var chapter = version.Chapters.SingleOrDefault(c => c.Id == chapterId);
        if (chapter is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Rubro no encontrado.");
        }

        return await ExecuteMutationAndRecalculateAsync(
            projectId,
            versionId,
            _ =>
            {
                projectRepository.RemoveProjectChapter(chapter);
                return Task.CompletedTask;
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> CreateSubChapterAsync(
        Guid projectId,
        Guid versionId,
        Guid chapterId,
        CreateProjectSubChapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var chapter = version.Chapters.SingleOrDefault(c => c.Id == chapterId);
        if (chapter is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Rubro padre no encontrado.");
        }

        var existingCodes = chapter.SubChapters.Select(s => s.Code).ToList();
        string resolvedCode;
        try
        {
            resolvedCode = string.IsNullOrWhiteSpace(request.Code)
                ? AlphanumericCodeGenerator.NextSubChapterCode(chapter.Code, existingCodes)
                : AlphanumericCodeGenerator.ValidateSubChapterCode(request.Code, chapter.Code);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (existingCodes.Contains(resolvedCode, StringComparer.Ordinal))
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.Conflict,
                $"Ya existe el subrubro '{resolvedCode}' en el rubro '{chapter.Code}'.");
        }

        ProjectSubChapter subChapter;
        try
        {
            subChapter = ProjectSubChapter.Create(
                version.TenantId!.Value,
                chapter.Id,
                sourceCatalogSubChapterId: null,
                chapter.Code,
                resolvedCode,
                request.Name,
                request.Description,
                request.SortOrder > 0 ? request.SortOrder : existingCodes.Count + 1);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteMutationAndRecalculateAsync(
            projectId,
            versionId,
            async ct => await projectRepository.AddProjectSubChaptersAsync([subChapter], ct).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> UpdateSubChapterAsync(
        Guid projectId,
        Guid versionId,
        Guid subChapterId,
        UpdateProjectSubChapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var subChapter = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SingleOrDefault(s => s.Id == subChapterId);
        if (subChapter is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Subrubro no encontrado.");
        }

        try
        {
            subChapter.Update(request.Name, request.Description, request.SortOrder > 0 ? request.SortOrder : subChapter.SortOrder);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteMutationAndRecalculateAsync(projectId, versionId, _ => Task.CompletedTask, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> DeleteSubChapterAsync(
        Guid projectId,
        Guid versionId,
        Guid subChapterId,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var subChapter = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SingleOrDefault(s => s.Id == subChapterId);
        if (subChapter is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Subrubro no encontrado.");
        }

        return await ExecuteMutationAndRecalculateAsync(
            projectId,
            versionId,
            _ =>
            {
                projectRepository.RemoveProjectSubChapter(subChapter);
                return Task.CompletedTask;
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> CreateItemAsync(
        Guid projectId,
        Guid versionId,
        Guid subChapterId,
        CreateProjectItemRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var subChapter = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SingleOrDefault(s => s.Id == subChapterId);
        if (subChapter is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Subrubro padre no encontrado.");
        }

        var existingCodes = subChapter.Items.Select(i => i.Code).ToList();
        string resolvedCode;
        try
        {
            resolvedCode = string.IsNullOrWhiteSpace(request.Code)
                ? AlphanumericCodeGenerator.NextItemCode(subChapter.Code, existingCodes)
                : AlphanumericCodeGenerator.ValidateItemCode(request.Code, subChapter.Code);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (existingCodes.Contains(resolvedCode, StringComparer.Ordinal))
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.Conflict,
                $"Ya existe el ítem '{resolvedCode}' en el subrubro '{subChapter.Code}'.");
        }

        ProjectItem item;
        try
        {
            item = ProjectItem.Create(
                version.TenantId!.Value,
                subChapter.Id,
                sourceCatalogItemId: null,
                subChapter.Code,
                resolvedCode,
                request.Name,
                request.Unit,
                request.Quantity,
                request.TechnicalDescription,
                request.SortOrder > 0 ? request.SortOrder : existingCodes.Count + 1,
                request.SourceReferenceCode,
                request.LaborTrade,
                request.CrewComposition,
                request.StandardLaborHoursPerUnit ?? 0m,
                request.LaborConditioningFactor ?? CatalogItem.DefaultLaborConditioningFactor,
                request.LaborConditioningNotes,
                request.RequiredEquipmentNotes,
                request.OfficialHoursPerUnit ?? 0m,
                request.HelperHoursPerUnit ?? 0m,
                request.DefaultOfficials ?? CatalogItem.DefaultOfficialsCount,
                request.DefaultHelpers ?? CatalogItem.DefaultHelpersCount,
                request.RecommendedMaxCrews ?? CatalogItem.DefaultRecommendedMaxCrews,
                request.TechnicalLagDays ?? 0,
                request.ProductivitySourceReference);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteMutationAndRecalculateAsync(
            projectId,
            versionId,
            async ct => await projectRepository.AddProjectItemsAsync([item], ct).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> UpdateItemAsync(
        Guid projectId,
        Guid versionId,
        Guid itemId,
        UpdateBudgetItemRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var subChapter = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SingleOrDefault(s => s.Items.Any(i => i.Id == itemId));
        var item = subChapter?.Items.Single(i => i.Id == itemId);

        if (item is null || subChapter is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Ítem del presupuesto no encontrado.");
        }

        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            var normalizedCode = request.Code.Trim().ToUpperInvariant();
            if (!string.Equals(normalizedCode, item.Code, StringComparison.Ordinal)
                && subChapter.Items.Any(i => i.Id != item.Id && string.Equals(i.Code, normalizedCode, StringComparison.Ordinal)))
            {
                return OperationResult.Failure<CalculatedBudgetTreeDto>(
                    OperationErrorKind.Conflict,
                    $"Ya existe el ítem '{normalizedCode}' en el subrubro '{subChapter.Code}'.");
            }
        }

        try
        {
            item.Update(
                request.Name,
                request.Unit,
                request.Quantity,
                request.TechnicalDescription,
                request.Code,
                subChapter.Code,
                request.SourceReferenceCode,
                request.LaborTrade,
                request.CrewComposition,
                request.StandardLaborHoursPerUnit,
                request.LaborConditioningFactor,
                request.LaborConditioningNotes,
                request.RequiredEquipmentNotes,
                updateSourceReferenceCode: false,
                request.OfficialHoursPerUnit,
                request.HelperHoursPerUnit,
                request.DefaultOfficials,
                request.DefaultHelpers,
                request.RecommendedMaxCrews,
                request.TechnicalLagDays,
                request.ProductivitySourceReference);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteMutationAndRecalculateAsync(projectId, versionId, _ => Task.CompletedTask, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> DeleteItemAsync(
        Guid projectId,
        Guid versionId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var item = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Ítem del presupuesto no encontrado.");
        }

        return await ExecuteMutationAndRecalculateAsync(
            projectId,
            versionId,
            _ =>
            {
                projectRepository.RemoveProjectItem(item);
                return Task.CompletedTask;
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> AddItemResourceAsync(
        Guid projectId,
        Guid versionId,
        Guid itemId,
        CreateProjectItemResourceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var item = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Ítem del presupuesto no encontrado.");
        }

        Guid? sourceCatalogResourceId = null;
        string code;
        ResourceType resourceType;
        string name;
        string unit;
        string currencyCode;
        decimal unitPrice;

        if (request.CatalogResourceId.HasValue)
        {
            var catalogRes = await catalogRepository.GetResourceByIdAsync(request.CatalogResourceId.Value, cancellationToken)
                .ConfigureAwait(false);
            if (catalogRes is null)
            {
                return NotFound<CalculatedBudgetTreeDto>("Insumo de catálogo no encontrado.");
            }

            sourceCatalogResourceId = catalogRes.Id;
            code = catalogRes.Code;
            resourceType = catalogRes.Type;
            name = string.IsNullOrWhiteSpace(request.ResourceName) ? catalogRes.Name : request.ResourceName;
            unit = string.IsNullOrWhiteSpace(request.Unit) ? catalogRes.Unit : request.Unit;
            currencyCode = string.IsNullOrWhiteSpace(request.CurrencyCode) ? catalogRes.CurrencyCode : request.CurrencyCode;
            unitPrice = request.UnitPrice ?? catalogRes.UnitPrice;
        }
        else
        {
            if (!Enum.TryParse<ResourceType>(request.ResourceType?.Trim(), ignoreCase: true, out resourceType)
                || !Enum.IsDefined(resourceType))
            {
                return OperationResult.Failure<CalculatedBudgetTreeDto>(
                    OperationErrorKind.Validation,
                    "Debe especificar un tipo de insumo válido (Material, Labor, Equipment, Subcontract).");
            }

            var existingCodes = item.Resources.Select(r => r.ResourceCode).ToList();
            try
            {
                code = string.IsNullOrWhiteSpace(request.ResourceCode)
                    ? AlphanumericCodeGenerator.NextResourceCode(resourceType, existingCodes)
                    : AlphanumericCodeGenerator.ValidateResourceCode(request.ResourceCode, resourceType);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
            }

            name = request.ResourceName ?? string.Empty;
            unit = request.Unit ?? string.Empty;
            currencyCode = string.IsNullOrWhiteSpace(request.CurrencyCode) ? version.BaseCurrencyCode : request.CurrencyCode;
            unitPrice = request.UnitPrice ?? 0m;
        }

        if (item.Resources.Any(r => string.Equals(r.ResourceCode, code, StringComparison.Ordinal)))
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.Conflict,
                $"El insumo '{code}' ya existe dentro del APU del ítem '{item.Code}'.");
        }

        ProjectItemResource newLine;
        try
        {
            newLine = ProjectItemResource.Create(
                version.TenantId!.Value,
                item.Id,
                sourceCatalogResourceId,
                code,
                resourceType,
                name,
                unit,
                currencyCode,
                unitPrice,
                request.ConsumptionPerUnit,
                request.TheoreticalWastePercent);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteMutationAndRecalculateAsync(
            projectId,
            versionId,
            async ct => await projectRepository.AddProjectItemResourcesAsync([newLine], ct).ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> UpdateItemResourceAsync(
        Guid projectId,
        Guid versionId,
        Guid itemId,
        Guid resourceId,
        UpdateBudgetItemResourceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var resource = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .Where(i => i.Id == itemId)
            .SelectMany(i => i.Resources)
            .SingleOrDefault(r => r.Id == resourceId);

        if (resource is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Insumo del APU no encontrado.");
        }

        try
        {
            resource.Update(
                request.ResourceName,
                request.Unit,
                request.CurrencyCode,
                request.UnitPrice,
                request.Yield,
                request.WastePercentage);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteMutationAndRecalculateAsync(projectId, versionId, _ => Task.CompletedTask, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> DeleteItemResourceAsync(
        Guid projectId,
        Guid versionId,
        Guid itemId,
        Guid resourceId,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var resource = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .Where(i => i.Id == itemId)
            .SelectMany(i => i.Resources)
            .SingleOrDefault(r => r.Id == resourceId);

        if (resource is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Insumo del APU no encontrado.");
        }

        return await ExecuteMutationAndRecalculateAsync(
            projectId,
            versionId,
            _ =>
            {
                projectRepository.RemoveProjectItemResource(resource);
                return Task.CompletedTask;
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<CalculatedBudgetTreeDto>> SyncItemLaborHoursAsync(
        Guid projectId,
        Guid versionId,
        Guid itemId,
        SyncItemLaborHoursRequest? request,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CalculatedBudgetTreeDto>(version);
        }

        var item = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Ítem del presupuesto no encontrado.");
        }

        var effectiveHours = item.CalculateEffectiveLaborHoursPerUnit();
        if (effectiveHours <= 0m)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.Validation,
                "Las horas efectivas de mano de obra del ítem deben ser mayores a cero para sincronizar el APU.");
        }

        var laborLines = item.Resources
            .Where(r => r.ResourceType == ResourceType.Labor)
            .OrderBy(r => r.ResourceCode, StringComparer.Ordinal)
            .ToList();

        ProjectItemResource? targetLine;
        if (request?.ResourceId is { } requestedResourceId)
        {
            targetLine = laborLines.SingleOrDefault(r => r.Id == requestedResourceId);
            if (targetLine is null)
            {
                return OperationResult.Failure<CalculatedBudgetTreeDto>(
                    OperationErrorKind.Validation,
                    "La línea de insumo especificada no existe o no corresponde a Mano de Obra (MO-*).");
            }
        }
        else if (laborLines.Count == 1)
        {
            targetLine = laborLines[0];
        }
        else if (laborLines.Count == 0)
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.Validation,
                $"El ítem '{item.Code}' no posee ninguna línea de Mano de Obra (MO-*) en su APU para sincronizar.");
        }
        else
        {
            return OperationResult.Failure<CalculatedBudgetTreeDto>(
                OperationErrorKind.Validation,
                $"El ítem '{item.Code}' posee múltiples líneas de Mano de Obra (MO-*). Especifique ResourceId.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var previousYield = targetLine.Yield;

        return await ExecuteMutationAndRecalculateAsync(
            projectId,
            versionId,
            async ct =>
            {
                targetLine.Update(
                    targetLine.ResourceName,
                    targetLine.Unit,
                    targetLine.CurrencyCode,
                    targetLine.UnitPrice,
                    effectiveHours,
                    targetLine.WastePercentage);

                await projectRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        version.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "BUDGET_ITEM_LABOR_HOURS_SYNCED",
                        nameof(ProjectItem),
                        item.Id.ToString(),
                        $"Sincronización MO en {item.Code} ({targetLine.ResourceCode}): {previousYield:F6} -> {effectiveHours:F6} hs/u (Std {item.StandardLaborHoursPerUnit:F6} x Factor {item.LaborConditioningFactor:F6}).",
                        nowUtc),
                    ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<ImportFromCatalogResultDto>> ImportFromCatalogAsync(
        Guid projectId,
        Guid versionId,
        ImportFromCatalogRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<ImportFromCatalogResultDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<ImportFromCatalogResultDto>(version);
        }

        var hasTemplateCode = !string.IsNullOrWhiteSpace(request.TemplateCode);
        var requestedChapterIds = new HashSet<Guid>(request.ChapterIds ?? []);
        var requestedSubChapterIds = new HashSet<Guid>(request.SubChapterIds ?? []);
        var requestedItemSelections = new Dictionary<Guid, decimal?>();

        if (request.Items is not null)
        {
            foreach (var selection in request.Items)
            {
                if (selection.CatalogItemId == Guid.Empty)
                {
                    return OperationResult.Failure<ImportFromCatalogResultDto>(
                        OperationErrorKind.Validation,
                        "El identificador de ítem de catálogo no puede estar vacío.");
                }

                if (selection.InitialQuantity is < 0m)
                {
                    return OperationResult.Failure<ImportFromCatalogResultDto>(
                        OperationErrorKind.Validation,
                        "La cantidad inicial de cómputo debe ser mayor o igual a cero.");
                }

                requestedItemSelections[selection.CatalogItemId] = selection.InitialQuantity;
            }
        }

        var hasExplicitIds = requestedChapterIds.Count > 0
            || requestedSubChapterIds.Count > 0
            || requestedItemSelections.Count > 0;

        if (!hasTemplateCode && !hasExplicitIds)
        {
            return OperationResult.Failure<ImportFromCatalogResultDto>(
                OperationErrorKind.Validation,
                "Debe indicar templateCode o al menos un rubro, subrubro o ítem de catálogo para importar.");
        }

        var templates = await catalogRepository.GetTemplatesWithTreesAsync(
            version.TenantId,
            includeGlobal: true,
            hasTemplateCode ? request.TemplateCode : null,
            cancellationToken).ConfigureAwait(false);

        if (hasTemplateCode && templates.Count == 0)
        {
            return OperationResult.Failure<ImportFromCatalogResultDto>(
                OperationErrorKind.NotFound,
                $"No se encontró una plantilla de catálogo accesible con código '{request.TemplateCode!.Trim().ToUpperInvariant()}'.");
        }

        var foundChapterIds = new HashSet<Guid>();
        var foundSubChapterIds = new HashSet<Guid>();
        var foundItemIds = new HashSet<Guid>();

        var selectedPlan = new List<(
            CatalogChapter Chapter,
            List<(CatalogSubChapter SubChapter, List<(CatalogItem Item, decimal InitialQuantity)> Items)> SubChapters)>();

        var importWholeTemplates = hasTemplateCode && !hasExplicitIds;

        foreach (var template in templates.OrderBy(t => t.Typology).ThenBy(t => t.Code, StringComparer.Ordinal))
        {
            foreach (var srcChapter in template.Chapters.OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal))
            {
                var chapterExplicit = requestedChapterIds.Contains(srcChapter.Id);
                if (chapterExplicit)
                {
                    foundChapterIds.Add(srcChapter.Id);
                }

                var includeWholeChapter = importWholeTemplates || chapterExplicit;
                var selectedSubChapters = new List<(CatalogSubChapter SubChapter, List<(CatalogItem Item, decimal InitialQuantity)> Items)>();

                foreach (var srcSub in srcChapter.SubChapters.OrderBy(s => s.SortOrder).ThenBy(s => s.Code, StringComparer.Ordinal))
                {
                    var subExplicit = requestedSubChapterIds.Contains(srcSub.Id);
                    if (subExplicit)
                    {
                        foundSubChapterIds.Add(srcSub.Id);
                    }

                    var includeWholeSub = includeWholeChapter || subExplicit;
                    var selectedItems = new List<(CatalogItem Item, decimal InitialQuantity)>();

                    foreach (var srcItem in srcSub.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Code, StringComparer.Ordinal))
                    {
                        var itemExplicit = requestedItemSelections.TryGetValue(srcItem.Id, out var explicitQty);
                        if (itemExplicit)
                        {
                            foundItemIds.Add(srcItem.Id);
                        }

                        if (includeWholeSub || itemExplicit)
                        {
                            var resolvedQuantity = itemExplicit && explicitQty.HasValue
                                ? explicitQty.Value
                                : 0m;
                            selectedItems.Add((srcItem, resolvedQuantity));
                        }
                    }

                    if (includeWholeSub || selectedItems.Count > 0)
                    {
                        selectedSubChapters.Add((srcSub, selectedItems));
                    }
                }

                if (includeWholeChapter || selectedSubChapters.Count > 0)
                {
                    selectedPlan.Add((srcChapter, selectedSubChapters));
                }
            }
        }

        var missingChapterIds = requestedChapterIds.Except(foundChapterIds).ToList();
        var missingSubChapterIds = requestedSubChapterIds.Except(foundSubChapterIds).ToList();
        var missingItemIds = requestedItemSelections.Keys.Except(foundItemIds).ToList();

        if (missingChapterIds.Count > 0 || missingSubChapterIds.Count > 0 || missingItemIds.Count > 0)
        {
            return OperationResult.Failure<ImportFromCatalogResultDto>(
                OperationErrorKind.Validation,
                "Uno o más rubros, subrubros o ítems seleccionados no existen o no son accesibles en el catálogo.");
        }

        if (selectedPlan.Count == 0)
        {
            return OperationResult.Failure<ImportFromCatalogResultDto>(
                OperationErrorKind.Validation,
                "La selección de catálogo no produjo rubros ni ítems para importar.");
        }

        var tenantId = version.TenantId!.Value;
        var existingChapterCodes = version.Chapters.Select(c => c.Code).ToList();
        var chapterBySourceId = version.Chapters
            .Where(c => c.SourceCatalogChapterId.HasValue)
            .GroupBy(c => c.SourceCatalogChapterId!.Value)
            .ToDictionary(g => g.Key, g => g.First());
        var chapterByNormalizedName = version.Chapters
            .GroupBy(c => NormalizeNameKey(c.Name), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var subCodesByChapter = version.Chapters.ToDictionary(
            c => c.Id,
            c => c.SubChapters.Select(s => s.Code).ToList());
        var subsBySourceIdByChapter = version.Chapters.ToDictionary(
            c => c.Id,
            c => c.SubChapters
                .Where(s => s.SourceCatalogSubChapterId.HasValue)
                .GroupBy(s => s.SourceCatalogSubChapterId!.Value)
                .ToDictionary(g => g.Key, g => g.First()));
        var subsByNameByChapter = version.Chapters.ToDictionary(
            c => c.Id,
            c => c.SubChapters
                .GroupBy(s => NormalizeNameKey(s.Name), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal));
        var itemCodesBySub = version.Chapters
            .SelectMany(c => c.SubChapters)
            .ToDictionary(s => s.Id, s => s.Items.Select(i => i.Code).ToList());

        var newChapters = new List<ProjectChapter>();
        var newSubChapters = new List<ProjectSubChapter>();
        var newItems = new List<ProjectItem>();
        var newResources = new List<ProjectItemResource>();

        var reusedChapters = new HashSet<Guid>();
        var reusedSubChapters = new HashSet<Guid>();
        var nextChapterSort = version.Chapters.Select(c => c.SortOrder).DefaultIfEmpty(0).Max();

        foreach (var (srcChapter, subPlans) in selectedPlan)
        {
            var chapterNameKey = NormalizeNameKey(srcChapter.Name);
            ProjectChapter targetChapter;

            if (chapterBySourceId.TryGetValue(srcChapter.Id, out var matchedBySrc))
            {
                targetChapter = matchedBySrc;
                reusedChapters.Add(targetChapter.Id);
            }
            else if (chapterByNormalizedName.TryGetValue(chapterNameKey, out var matchedByName))
            {
                targetChapter = matchedByName;
                reusedChapters.Add(targetChapter.Id);
            }
            else
            {
                var chapterCode = !existingChapterCodes.Contains(srcChapter.Code, StringComparer.Ordinal)
                    ? srcChapter.Code
                    : AlphanumericCodeGenerator.NextChapterCode(existingChapterCodes);
                existingChapterCodes.Add(chapterCode);
                nextChapterSort++;

                targetChapter = ProjectChapter.Create(
                    tenantId,
                    version.Id,
                    srcChapter.Id,
                    chapterCode,
                    srcChapter.Name,
                    srcChapter.Description,
                    nextChapterSort);
                newChapters.Add(targetChapter);
                chapterBySourceId[srcChapter.Id] = targetChapter;
                chapterByNormalizedName[chapterNameKey] = targetChapter;
                subCodesByChapter[targetChapter.Id] = [];
                subsBySourceIdByChapter[targetChapter.Id] = [];
                subsByNameByChapter[targetChapter.Id] = [];
            }

            var chapterSubCodes = subCodesByChapter[targetChapter.Id];
            var chapterSubsBySource = subsBySourceIdByChapter[targetChapter.Id];
            var chapterSubsByName = subsByNameByChapter[targetChapter.Id];
            var nextSubSort = chapterSubCodes.Count;

            foreach (var (srcSub, itemPlans) in subPlans)
            {
                var subNameKey = NormalizeNameKey(srcSub.Name);
                ProjectSubChapter targetSub;

                if (chapterSubsBySource.TryGetValue(srcSub.Id, out var matchedSubBySrc))
                {
                    targetSub = matchedSubBySrc;
                    reusedSubChapters.Add(targetSub.Id);
                }
                else if (chapterSubsByName.TryGetValue(subNameKey, out var matchedSubByName))
                {
                    targetSub = matchedSubByName;
                    reusedSubChapters.Add(targetSub.Id);
                }
                else
                {
                    var canKeepSubCode = srcSub.Code.StartsWith($"{targetChapter.Code}.", StringComparison.Ordinal)
                        && !chapterSubCodes.Contains(srcSub.Code, StringComparer.Ordinal);
                    var subCode = canKeepSubCode
                        ? srcSub.Code
                        : AlphanumericCodeGenerator.NextSubChapterCode(targetChapter.Code, chapterSubCodes);
                    chapterSubCodes.Add(subCode);
                    nextSubSort++;

                    targetSub = ProjectSubChapter.Create(
                        tenantId,
                        targetChapter.Id,
                        srcSub.Id,
                        targetChapter.Code,
                        subCode,
                        srcSub.Name,
                        srcSub.Description,
                        nextSubSort);
                    newSubChapters.Add(targetSub);
                    chapterSubsBySource[srcSub.Id] = targetSub;
                    chapterSubsByName[subNameKey] = targetSub;
                    itemCodesBySub[targetSub.Id] = [];
                }

                var subItemCodes = itemCodesBySub[targetSub.Id];
                var nextItemSort = subItemCodes.Count;

                foreach (var (srcItem, initialQuantity) in itemPlans)
                {
                    var canKeepItemCode = srcItem.Code.StartsWith($"{targetSub.Code}.", StringComparison.Ordinal)
                        && !subItemCodes.Contains(srcItem.Code, StringComparer.Ordinal);
                    var itemCode = canKeepItemCode
                        ? srcItem.Code
                        : AlphanumericCodeGenerator.NextItemCode(targetSub.Code, subItemCodes);
                    subItemCodes.Add(itemCode);
                    nextItemSort++;

                    var clonedItem = ProjectItem.Create(
                        tenantId,
                        targetSub.Id,
                        srcItem.Id,
                        targetSub.Code,
                        itemCode,
                        srcItem.Name,
                        srcItem.Unit,
                        initialQuantity,
                        srcItem.TechnicalDescription,
                        nextItemSort,
                        srcItem.SourceReferenceCode,
                        srcItem.LaborTrade,
                        srcItem.CrewComposition,
                        srcItem.StandardLaborHoursPerUnit,
                        srcItem.LaborConditioningFactor,
                        srcItem.LaborConditioningNotes,
                        srcItem.RequiredEquipmentNotes,
                        srcItem.OfficialHoursPerUnit,
                        srcItem.HelperHoursPerUnit,
                        srcItem.DefaultOfficials,
                        srcItem.DefaultHelpers,
                        srcItem.RecommendedMaxCrews,
                        srcItem.TechnicalLagDays,
                        srcItem.ProductivitySourceReference);
                    newItems.Add(clonedItem);

                    foreach (var srcLink in srcItem.ItemResources
                        .Where(ir => ir.CatalogResource is not null)
                        .OrderBy(ir => ir.CatalogResource!.Code, StringComparer.Ordinal))
                    {
                        var srcRes = srcLink.CatalogResource!;
                        var clonedRes = ProjectItemResource.Create(
                            tenantId,
                            clonedItem.Id,
                            srcRes.Id,
                            srcRes.Code,
                            srcRes.Type,
                            srcRes.Name,
                            srcRes.Unit,
                            srcRes.CurrencyCode,
                            srcRes.UnitPrice,
                            srcLink.Yield,
                            srcLink.WastePercentage);
                        newResources.Add(clonedRes);
                    }
                }
            }
        }

        var nowUtc = DateTimeOffset.UtcNow;
        CalculatedFinancialSummary? recalculatedSummary = null;

        await projectRepository.ExecuteInTransactionAsync(
            async ct =>
            {
                if (newChapters.Count > 0)
                {
                    await projectRepository.AddProjectChaptersAsync(newChapters, ct).ConfigureAwait(false);
                }

                if (newSubChapters.Count > 0)
                {
                    await projectRepository.AddProjectSubChaptersAsync(newSubChapters, ct).ConfigureAwait(false);
                }

                if (newItems.Count > 0)
                {
                    await projectRepository.AddProjectItemsAsync(newItems, ct).ConfigureAwait(false);
                }

                if (newResources.Count > 0)
                {
                    await projectRepository.AddProjectItemResourcesAsync(newResources, ct).ConfigureAwait(false);
                }

                await projectRepository.SaveChangesAsync(ct).ConfigureAwait(false);

                var reloaded = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, ct)
                    .ConfigureAwait(false);
                if (reloaded is not null)
                {
                    recalculatedSummary = IndirectAndFeeCalculationEngine.RecalculateAndApply(reloaded);
                    reloaded.Touch(nowUtc);

                    await projectRepository.AddAuditLogAsync(
                        AuditLog.Create(
                            reloaded.TenantId,
                            tenantContext.UserId,
                            tenantContext.UserEmail,
                            "BUDGET_IMPORTED_FROM_CATALOG",
                            nameof(BudgetVersion),
                            reloaded.Id.ToString(),
                            $"Importación desde catálogo en {reloaded.VersionCode}: +{newChapters.Count} rubro(s), +{newSubChapters.Count} subrubro(s), +{newItems.Count} ítem(s), +{newResources.Count} insumo(s) APU.",
                            nowUtc),
                        ct).ConfigureAwait(false);

                    await projectRepository.SaveChangesAsync(ct).ConfigureAwait(false);
                }
            },
            cancellationToken).ConfigureAwait(false);

        if (recalculatedSummary is null)
        {
            return NotFound<ImportFromCatalogResultDto>("Versión de presupuesto no encontrada.");
        }

        return OperationResult.Success(new ImportFromCatalogResultDto(
            newChapters.Count,
            newSubChapters.Count,
            newItems.Count,
            newResources.Count,
            reusedChapters.Count,
            reusedSubChapters.Count,
            recalculatedSummary.DirectTotalPrimary,
            recalculatedSummary.IndirectTotalPrimary,
            recalculatedSummary.TotalFeesAndContributionsPrimary,
            recalculatedSummary.GrandTotalPrimary,
            MapTree(recalculatedSummary.DirectBudget)));
    }

    private static string NormalizeNameKey(string name) =>
        name.Trim().ToUpperInvariant();

    private async Task<OperationResult<CalculatedBudgetTreeDto>> ExecuteMutationAndRecalculateAsync(
        Guid projectId,
        Guid versionId,
        Func<CancellationToken, Task> mutateAsync,
        CancellationToken cancellationToken)
    {
        CalculatedBudgetTree? recalculated = null;

        await projectRepository.ExecuteInTransactionAsync(
            async ct =>
            {
                await mutateAsync(ct).ConfigureAwait(false);
                await projectRepository.SaveChangesAsync(ct).ConfigureAwait(false);

                var reloaded = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, ct)
                    .ConfigureAwait(false);
                if (reloaded is not null)
                {
                    var financialSummary = IndirectAndFeeCalculationEngine.RecalculateAndApply(reloaded);
                    recalculated = financialSummary.DirectBudget;
                    reloaded.Touch(DateTimeOffset.UtcNow);
                    await projectRepository.SaveChangesAsync(ct).ConfigureAwait(false);
                }
            },
            cancellationToken).ConfigureAwait(false);

        if (recalculated is null)
        {
            return NotFound<CalculatedBudgetTreeDto>("Versión de presupuesto no encontrada.");
        }

        return OperationResult.Success(MapTree(recalculated));
    }

    private static OperationResult<T> NotFound<T>(string message) =>
        OperationResult.Failure<T>(OperationErrorKind.NotFound, message);

    private static OperationResult<T> ImmutableConflict<T>(BudgetVersion version) =>
        OperationResult.Failure<T>(
            OperationErrorKind.Conflict,
            $"La versión {version.VersionCode} es inmutable y no admite modificaciones.");

    internal static CalculatedBudgetTreeDto MapTree(CalculatedBudgetTree tree) =>
        new(
            tree.BudgetVersionId,
            tree.ProjectId,
            tree.VersionCode,
            tree.Type == BudgetVersionType.Base ? "BASE" : "ADICIONAL",
            tree.Status switch
            {
                BudgetVersionStatus.Draft => "BORRADOR",
                BudgetVersionStatus.Issued => "EMITIDO",
                BudgetVersionStatus.Frozen => "CONGELADO",
                _ => "BORRADOR"
            },
            tree.BaseCurrencyCode,
            tree.SecondaryCurrencyCode,
            tree.DisplayCurrencyCode,
            tree.ExchangeRateId,
            tree.AppliedExchangeRateValue,
            tree.AppliedExchangeRateDate,
            tree.AppliedExchangeRateType,
            tree.AppliedExchangeRateSourceNote,
            tree.MaterialsDirectTotal,
            tree.LaborDirectTotal,
            tree.EquipmentDirectTotal,
            tree.SubcontractDirectTotal,
            tree.ProjectDirectTotal,
            tree.TotalPrimaryCurrency,
            tree.TotalSecondaryCurrency,
            tree.MaterialsDirectTotalSecondary,
            tree.LaborDirectTotalSecondary,
            tree.EquipmentDirectTotalSecondary,
            tree.SubcontractDirectTotalSecondary,
            tree.Chapters.Select(c => new CalculatedChapterDto(
                c.ChapterId,
                c.BudgetVersionId,
                c.Code,
                c.Name,
                c.Description,
                c.SortOrder,
                c.ChapterDirectTotal,
                c.ChapterDirectTotalSecondary,
                c.IncidencePercent,
                c.SubChapters.Select(s => new CalculatedSubChapterDto(
                    s.SubChapterId,
                    s.ChapterId,
                    s.Code,
                    s.Name,
                    s.Description,
                    s.SortOrder,
                    s.SubChapterDirectTotal,
                    s.SubChapterDirectTotalSecondary,
                    s.IncidencePercent,
                    s.Items.Select(i => new CalculatedItemDto(
                        i.ItemId,
                        i.SubChapterId,
                        i.SourceCatalogItemId,
                        i.Code,
                        i.Name,
                        i.Unit,
                        i.TakeoffQuantity,
                        i.TechnicalDescription,
                        i.SortOrder,
                        i.MaterialsUnitCost,
                        i.LaborUnitCost,
                        i.EquipmentUnitCost,
                        i.SubcontractUnitCost,
                        i.ItemDirectUnitCost,
                        i.ItemDirectUnitCostSecondary,
                        i.ItemDirectTotal,
                        i.ItemDirectTotalSecondary,
                        i.IncidencePercent,
                        i.Lines.Select(l => new CalculatedApuLineDto(
                            l.ResourceId,
                            l.SourceCatalogResourceId,
                            l.ResourceCode,
                            l.ResourceType.ToString(),
                            l.ResourceName,
                            l.Unit,
                            l.CurrencyCode,
                            l.NativeUnitPrice,
                            l.UnitPriceInBaseCurrency,
                            l.UnitPriceInSecondaryCurrency,
                            l.ConsumptionPerUnit,
                            l.TheoreticalWastePercent,
                            l.EffectiveQuantity,
                            l.LineDirectCost,
                            l.LineDirectCostSecondary)).ToList(),
                        i.SourceReferenceCode,
                        i.LaborTrade,
                        i.CrewComposition,
                        i.StandardLaborHoursPerUnit,
                        i.LaborConditioningFactor,
                        i.EffectiveLaborHoursPerUnit,
                        i.LaborConditioningNotes,
                        i.RequiredEquipmentNotes)).ToList())).ToList())).ToList());
}

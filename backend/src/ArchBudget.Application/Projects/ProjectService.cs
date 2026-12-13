using ArchBudget.Application.Catalog;
using ArchBudget.Application.Common;
using ArchBudget.Application.Economics;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Projects;

public sealed class ProjectService(
    IProjectRepository projectRepository,
    ICatalogRepository catalogRepository,
    IEconomicsRepository economicsRepository,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<IReadOnlyList<ProjectSummaryDto>>> GetProjectsAsync(
        CancellationToken cancellationToken)
    {
        if (!tenantContext.TenantId.HasValue && !tenantContext.IsPlatformAdmin)
        {
            return ForbiddenNoTenant<IReadOnlyList<ProjectSummaryDto>>();
        }

        var projects = await projectRepository.GetProjectsWithVersionsAsync(cancellationToken)
            .ConfigureAwait(false);

        var summaries = new List<ProjectSummaryDto>();
        foreach (var project in projects.OrderByDescending(p => p.CreatedAtUtc))
        {
            var latestVersion = SelectLatestVersion(project.Versions);
            if (latestVersion is null)
            {
                continue;
            }

            summaries.Add(new ProjectSummaryDto(
                project.Id,
                project.Code,
                project.Name,
                project.Location,
                project.CoveredAreaM2,
                project.SemiCoveredAreaM2,
                project.ClientName,
                latestVersion.Id,
                latestVersion.VersionCode,
                MapVersionType(latestVersion.Type),
                MapVersionStatus(latestVersion.Status),
                latestVersion.BaseCurrencyCode,
                latestVersion.SecondaryCurrencyCode,
                latestVersion.DirectTotal,
                project.Versions.Count,
                project.CreatedAtUtc));
        }

        return OperationResult.Success<IReadOnlyList<ProjectSummaryDto>>(summaries);
    }

    public async Task<OperationResult<ProjectDetailDto>> GetProjectDetailAsync(
        Guid projectId,
        Guid? versionId,
        CancellationToken cancellationToken)
    {
        var project = await projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        if (project is null)
        {
            return OperationResult.Failure<ProjectDetailDto>(OperationErrorKind.NotFound, "Proyecto no encontrado.");
        }

        var targetVersionId = versionId ?? SelectLatestVersion(project.Versions)?.Id;
        if (!targetVersionId.HasValue)
        {
            return OperationResult.Failure<ProjectDetailDto>(
                OperationErrorKind.NotFound,
                "El proyecto no posee versiones de presupuesto.");
        }

        var fullVersion = await projectRepository.GetVersionWithTreeAsync(project.Id, targetVersionId.Value, cancellationToken)
            .ConfigureAwait(false);
        if (fullVersion is null)
        {
            return OperationResult.Failure<ProjectDetailDto>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        return OperationResult.Success(MapProjectDetail(project, fullVersion));
    }

    public async Task<OperationResult<ProjectDetailDto>> CreateProjectAsync(
        CreateProjectRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!tenantContext.TenantId.HasValue)
        {
            return ForbiddenNoTenant<ProjectDetailDto>();
        }

        var tenantId = tenantContext.TenantId.Value;
        var nowUtc = DateTimeOffset.UtcNow;
        var existingYearCodes = await projectRepository.GetProjectCodesForYearAsync(nowUtc.Year, cancellationToken)
            .ConfigureAwait(false);
        var projectCode = AlphanumericCodeGenerator.NextProjectCode(nowUtc.Year, existingYearCodes);

        var resolvedBaseCurrency = string.IsNullOrWhiteSpace(request.BaseCurrencyCode) ? "ARS" : request.BaseCurrencyCode.Trim().ToUpperInvariant();
        var resolvedSecondaryCurrency = string.IsNullOrWhiteSpace(request.SecondaryCurrencyCode) ? "USD" : request.SecondaryCurrencyCode.Trim().ToUpperInvariant();
        var latestRate = await economicsRepository.GetLatestExchangeRateAsync(
            resolvedBaseCurrency,
            resolvedSecondaryCurrency,
            cancellationToken).ConfigureAwait(false);

        Project project;
        BudgetVersion v1;
        try
        {
            project = Project.Create(
                tenantId,
                projectCode,
                request.Name,
                request.Location,
                request.CoveredAreaM2,
                request.SemiCoveredAreaM2,
                request.ClientName,
                request.ClientTaxId,
                request.ClientAddress,
                request.ClientContact,
                request.ExecutionTermDays,
                request.OfferValidityDays,
                request.PaymentTerms,
                request.Exclusions,
                request.TechnicalNotes,
                nowUtc);

            v1 = BudgetVersion.Create(
                tenantId,
                project.Id,
                versionNumber: 1,
                BudgetVersionType.Base,
                baseVersionId: null,
                resolvedBaseCurrency,
                resolvedSecondaryCurrency,
                nowUtc,
                latestRate?.Id,
                latestRate?.Rate,
                latestRate?.EffectiveDate,
                latestRate?.RateType,
                latestRate?.SourceNote);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ProjectDetailDto>(OperationErrorKind.Validation, ex.Message);
        }

        await projectRepository.AddProjectAsync(project, cancellationToken).ConfigureAwait(false);
        await projectRepository.AddBudgetVersionAsync(v1, cancellationToken).ConfigureAwait(false);

        if (request.PresetTemplateIds is { Count: > 0 })
        {
            var cloneError = await DeepCloneCatalogPresetsAsync(
                tenantId,
                v1,
                existingChapterCodes: [],
                existingChapterCount: 0,
                request.PresetTemplateIds,
                cancellationToken).ConfigureAwait(false);

            if (cloneError is not null)
            {
                return OperationResult.Failure<ProjectDetailDto>(OperationErrorKind.Validation, cloneError);
            }
        }

        await projectRepository.AddAuditLogAsync(
            AuditLog.Create(
                tenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "PROJECT_CREATED",
                nameof(Project),
                project.Id.ToString(),
                $"Alta de proyecto {project.Code} - {project.Name} con {request.PresetTemplateIds?.Count ?? 0} preset(s).",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var loadedForCalc = await projectRepository.GetVersionWithTreeAsync(project.Id, v1.Id, cancellationToken)
            .ConfigureAwait(false);
        if (loadedForCalc is not null)
        {
            BudgetCalculationEngine.RecalculateAndApply(loadedForCalc);
            await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return await GetProjectDetailAsync(project.Id, v1.Id, cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<ProjectDetailDto>> UpdateProjectAsync(
        Guid projectId,
        UpdateProjectRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var project = await projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        if (project is null)
        {
            return OperationResult.Failure<ProjectDetailDto>(OperationErrorKind.NotFound, "Proyecto no encontrado.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            project.UpdateCommercialData(
                request.Name,
                request.Location,
                request.CoveredAreaM2,
                request.SemiCoveredAreaM2,
                request.ClientName,
                request.ClientTaxId,
                request.ClientAddress,
                request.ClientContact,
                request.ExecutionTermDays,
                request.OfferValidityDays,
                request.PaymentTerms,
                request.Exclusions,
                request.TechnicalNotes,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ProjectDetailDto>(OperationErrorKind.Validation, ex.Message);
        }

        await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await GetProjectDetailAsync(project.Id, null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<BudgetVersionDetailDto>> ClonePresetsIntoVersionAsync(
        Guid projectId,
        Guid versionId,
        ClonePresetsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.PresetTemplateIds is null || request.PresetTemplateIds.Count == 0)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.Validation,
                "Debe seleccionar al menos un preset constructivo para clonar.");
        }

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<BudgetVersionDetailDto>(version);
        }

        var existingCodes = version.Chapters.Select(c => c.Code).ToList();
        var cloneError = await DeepCloneCatalogPresetsAsync(
            version.TenantId!.Value,
            version,
            existingCodes,
            version.Chapters.Count,
            request.PresetTemplateIds,
            cancellationToken).ConfigureAwait(false);

        if (cloneError is not null)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(OperationErrorKind.Validation, cloneError);
        }

        version.Touch(DateTimeOffset.UtcNow);
        await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var reloaded = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (reloaded is not null)
        {
            BudgetCalculationEngine.RecalculateAndApply(reloaded);
            await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return OperationResult.Success(MapVersionDetail(reloaded!));
    }

    public async Task<OperationResult<BudgetVersionDetailDto>> IssueVersionAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        if (version.Status != BudgetVersionStatus.Draft)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.Conflict,
                $"Solo se pueden emitir versiones en estado BORRADOR (actual: {MapVersionStatus(version.Status)}).");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var hash = BudgetSnapshotHasher.ComputeSha256(version);
        version.Issue(hash, nowUtc);

        await projectRepository.AddAuditLogAsync(
            AuditLog.Create(
                version.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "BUDGET_VERSION_ISSUED",
                nameof(BudgetVersion),
                version.Id.ToString(),
                $"Versión {version.VersionCode} emitida con hash {hash[..16]}...",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapVersionDetail(version));
    }

    public async Task<OperationResult<BudgetVersionDetailDto>> FreezeVersionAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        if (version.Status == BudgetVersionStatus.Frozen)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} ya se encuentra CONGELADA.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var hash = BudgetSnapshotHasher.ComputeSha256(version);
        version.Freeze(hash, nowUtc);

        await projectRepository.AddAuditLogAsync(
            AuditLog.Create(
                version.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "BUDGET_VERSION_FROZEN",
                nameof(BudgetVersion),
                version.Id.ToString(),
                $"Versión {version.VersionCode} congelada con hash {hash[..16]}...",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapVersionDetail(version));
    }

    public async Task<OperationResult<BudgetVersionDetailDto>> CreateNextVersionAsync(
        Guid projectId,
        CreateNextVersionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var project = await projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        if (project is null)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.NotFound,
                "Proyecto no encontrado.");
        }

        var sourceId = request.SourceVersionId
            ?? project.Versions
                .Where(v => v.Type == BudgetVersionType.Base)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefault()?.Id;

        if (!sourceId.HasValue)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.NotFound,
                "No se encontró una versión base de origen para clonar.");
        }

        var sourceVersion = await projectRepository.GetVersionWithTreeAsync(project.Id, sourceId.Value, cancellationToken)
            .ConfigureAwait(false);
        if (sourceVersion is null)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.NotFound,
                "La versión de origen indicada no existe.");
        }

        var nextBaseNumber = project.Versions
            .Where(v => v.Type == BudgetVersionType.Base)
            .Select(v => v.VersionNumber)
            .DefaultIfEmpty(0)
            .Max() + 1;

        var nowUtc = DateTimeOffset.UtcNow;
        var nextVersion = BudgetVersion.Create(
            project.TenantId!.Value,
            project.Id,
            nextBaseNumber,
            BudgetVersionType.Base,
            baseVersionId: sourceVersion.Id,
            sourceVersion.BaseCurrencyCode,
            sourceVersion.SecondaryCurrencyCode,
            nowUtc,
            sourceVersion.ExchangeRateId,
            sourceVersion.AppliedExchangeRateValue,
            sourceVersion.AppliedExchangeRateDate,
            sourceVersion.AppliedExchangeRateType,
            sourceVersion.AppliedExchangeRateSourceNote);

        await projectRepository.AddBudgetVersionAsync(nextVersion, cancellationToken).ConfigureAwait(false);
        await DeepCloneVersionTreeAsync(sourceVersion, nextVersion, cancellationToken).ConfigureAwait(false);

        await projectRepository.AddAuditLogAsync(
            AuditLog.Create(
                project.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "BUDGET_VERSION_CLONED",
                nameof(BudgetVersion),
                nextVersion.Id.ToString(),
                $"Nueva versión {nextVersion.VersionCode} creada desde {sourceVersion.VersionCode}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var loaded = await projectRepository.GetVersionWithTreeAsync(project.Id, nextVersion.Id, cancellationToken)
            .ConfigureAwait(false);
        return OperationResult.Success(MapVersionDetail(loaded!));
    }

    public async Task<OperationResult<BudgetVersionDetailDto>> CreateAdditionalVersionAsync(
        Guid projectId,
        CreateAdditionalVersionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var project = await projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        if (project is null)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.NotFound,
                "Proyecto no encontrado.");
        }

        var baseVersion = project.Versions.SingleOrDefault(v => v.Id == request.BaseVersionId);
        if (baseVersion is null)
        {
            return OperationResult.Failure<BudgetVersionDetailDto>(
                OperationErrorKind.NotFound,
                "La versión base de referencia para el adicional no existe.");
        }

        var nextAdditionalNumber = project.Versions
            .Where(v => v.Type == BudgetVersionType.Additional)
            .Select(v => v.VersionNumber)
            .DefaultIfEmpty(0)
            .Max() + 1;

        var nowUtc = DateTimeOffset.UtcNow;
        var additional = BudgetVersion.Create(
            project.TenantId!.Value,
            project.Id,
            nextAdditionalNumber,
            BudgetVersionType.Additional,
            baseVersion.Id,
            baseVersion.BaseCurrencyCode,
            baseVersion.SecondaryCurrencyCode,
            nowUtc,
            baseVersion.ExchangeRateId,
            baseVersion.AppliedExchangeRateValue,
            baseVersion.AppliedExchangeRateDate,
            baseVersion.AppliedExchangeRateType,
            baseVersion.AppliedExchangeRateSourceNote);

        await projectRepository.AddBudgetVersionAsync(additional, cancellationToken).ConfigureAwait(false);

        if (request.PresetTemplateIds is { Count: > 0 })
        {
            var cloneError = await DeepCloneCatalogPresetsAsync(
                project.TenantId.Value,
                additional,
                existingChapterCodes: [],
                existingChapterCount: 0,
                request.PresetTemplateIds,
                cancellationToken).ConfigureAwait(false);

            if (cloneError is not null)
            {
                return OperationResult.Failure<BudgetVersionDetailDto>(OperationErrorKind.Validation, cloneError);
            }
        }

        await projectRepository.AddAuditLogAsync(
            AuditLog.Create(
                project.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "BUDGET_ADDITIONAL_CREATED",
                nameof(BudgetVersion),
                additional.Id.ToString(),
                $"Adicional de obra {additional.VersionCode} vinculado a {baseVersion.VersionCode}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var loaded = await projectRepository.GetVersionWithTreeAsync(project.Id, additional.Id, cancellationToken)
            .ConfigureAwait(false);
        if (loaded is not null)
        {
            BudgetCalculationEngine.RecalculateAndApply(loaded);
            await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return OperationResult.Success(MapVersionDetail(loaded!));
    }

    public async Task<OperationResult<CatalogPriceSyncResult>> SyncCatalogPricesAsync(
        Guid projectId,
        Guid versionId,
        SyncCatalogPricesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<CatalogPriceSyncResult>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<CatalogPriceSyncResult>(version);
        }

        var catalogResources = await catalogRepository.GetResourcesAsync(
            version.TenantId,
            includeGlobal: true,
            typeFilter: null,
            search: null,
            cancellationToken).ConfigureAwait(false);

        var catalogById = catalogResources.ToDictionary(r => r.Id);
        // Prefer tenant-specific override over global resource if both share a code
        var catalogByCode = catalogResources
            .GroupBy(r => r.Code, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(x => x.TenantId.HasValue).First(),
                StringComparer.Ordinal);

        var changes = new List<CatalogPriceSyncChangeDto>();
        var updatedCount = 0;
        var unchangedCount = 0;

        foreach (var chapter in version.Chapters.OrderBy(c => c.Code, StringComparer.Ordinal))
        {
            foreach (var sub in chapter.SubChapters.OrderBy(s => s.Code, StringComparer.Ordinal))
            {
                foreach (var item in sub.Items.OrderBy(i => i.Code, StringComparer.Ordinal))
                {
                    foreach (var line in item.Resources.OrderBy(r => r.ResourceCode, StringComparer.Ordinal))
                    {
                        CatalogResource? source = null;
                        if (line.SourceCatalogResourceId.HasValue
                            && catalogById.TryGetValue(line.SourceCatalogResourceId.Value, out var direct))
                        {
                            source = direct;
                        }
                        else if (catalogByCode.TryGetValue(line.ResourceCode, out var byCode))
                        {
                            source = byCode;
                        }

                        if (source is null)
                        {
                            unchangedCount++;
                            continue;
                        }

                        var priceChanged = line.UnitPrice != source.UnitPrice
                            || !string.Equals(line.CurrencyCode, source.CurrencyCode, StringComparison.Ordinal);

                        if (priceChanged)
                        {
                            updatedCount++;
                            changes.Add(new CatalogPriceSyncChangeDto(
                                item.Code,
                                line.ResourceCode,
                                line.ResourceName,
                                line.CurrencyCode,
                                source.CurrencyCode,
                                line.UnitPrice,
                                source.UnitPrice));

                            if (!request.DryRun)
                            {
                                line.SyncPriceFromCatalog(source.UnitPrice, source.CurrencyCode);
                            }
                        }
                        else
                        {
                            unchangedCount++;
                        }
                    }
                }
            }
        }

        if (!request.DryRun && updatedCount > 0)
        {
            var nowUtc = DateTimeOffset.UtcNow;
            BudgetCalculationEngine.RecalculateAndApply(version);
            version.Touch(nowUtc);
            await projectRepository.AddAuditLogAsync(
                AuditLog.Create(
                    version.TenantId,
                    tenantContext.UserId,
                    tenantContext.UserEmail,
                    "BUDGET_PRICES_SYNCED",
                    nameof(BudgetVersion),
                    version.Id.ToString(),
                    $"Sincronización desde Biblioteca Maestra en {version.VersionCode}: {updatedCount} insumo(s) actualizados.",
                    nowUtc),
                cancellationToken).ConfigureAwait(false);
            await projectRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return OperationResult.Success(new CatalogPriceSyncResult(
            Applied: !request.DryRun,
            updatedCount,
            unchangedCount,
            changes));
    }

    private async Task<string?> DeepCloneCatalogPresetsAsync(
        Guid tenantId,
        BudgetVersion targetVersion,
        List<string> existingChapterCodes,
        int existingChapterCount,
        IReadOnlyList<Guid> templateIds,
        CancellationToken cancellationToken)
    {
        var newChapters = new List<ProjectChapter>();
        var newSubChapters = new List<ProjectSubChapter>();
        var newItems = new List<ProjectItem>();
        var newResources = new List<ProjectItemResource>();
        var chapterSortOrder = existingChapterCount;

        foreach (var templateId in templateIds.Distinct())
        {
            var template = await catalogRepository.GetTemplateWithTreeAsync(templateId, cancellationToken)
                .ConfigureAwait(false);
            if (template is null)
            {
                return $"La plantilla de catálogo '{templateId}' no existe o no es accesible.";
            }

            foreach (var srcChapter in template.Chapters.OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal))
            {
                var chapterCode = existingChapterCodes.Contains(srcChapter.Code, StringComparer.Ordinal)
                    ? AlphanumericCodeGenerator.NextChapterCode(existingChapterCodes)
                    : srcChapter.Code;
                existingChapterCodes.Add(chapterCode);
                chapterSortOrder++;

                var chapter = ProjectChapter.Create(
                    tenantId,
                    targetVersion.Id,
                    srcChapter.Id,
                    chapterCode,
                    srcChapter.Name,
                    srcChapter.Description,
                    chapterSortOrder);
                newChapters.Add(chapter);

                var subCodes = new List<string>();
                var subOrder = 0;
                foreach (var srcSub in srcChapter.SubChapters.OrderBy(s => s.SortOrder).ThenBy(s => s.Code, StringComparer.Ordinal))
                {
                    var subCode = AlphanumericCodeGenerator.NextSubChapterCode(chapter.Code, subCodes);
                    subCodes.Add(subCode);
                    subOrder++;

                    var sub = ProjectSubChapter.Create(
                        tenantId,
                        chapter.Id,
                        srcSub.Id,
                        chapter.Code,
                        subCode,
                        srcSub.Name,
                        srcSub.Description,
                        subOrder);
                    newSubChapters.Add(sub);

                    var itemCodes = new List<string>();
                    var itemOrder = 0;
                    foreach (var srcItem in srcSub.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Code, StringComparer.Ordinal))
                    {
                        var itemCode = AlphanumericCodeGenerator.NextItemCode(sub.Code, itemCodes);
                        itemCodes.Add(itemCode);
                        itemOrder++;

                        var item = ProjectItem.Create(
                            tenantId,
                            sub.Id,
                            srcItem.Id,
                            sub.Code,
                            itemCode,
                            srcItem.Name,
                            srcItem.Unit,
                            quantity: 1m,
                            srcItem.TechnicalDescription,
                            itemOrder,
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
                        newItems.Add(item);

                        foreach (var srcLink in srcItem.ItemResources.Where(ir => ir.CatalogResource is not null))
                        {
                            var srcRes = srcLink.CatalogResource!;
                            var clonedRes = ProjectItemResource.Create(
                                tenantId,
                                item.Id,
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
        }

        if (newChapters.Count > 0)
        {
            await projectRepository.AddProjectChaptersAsync(newChapters, cancellationToken).ConfigureAwait(false);
        }

        if (newSubChapters.Count > 0)
        {
            await projectRepository.AddProjectSubChaptersAsync(newSubChapters, cancellationToken).ConfigureAwait(false);
        }

        if (newItems.Count > 0)
        {
            await projectRepository.AddProjectItemsAsync(newItems, cancellationToken).ConfigureAwait(false);
        }

        if (newResources.Count > 0)
        {
            await projectRepository.AddProjectItemResourcesAsync(newResources, cancellationToken).ConfigureAwait(false);
        }

        return null;
    }

    private async Task DeepCloneVersionTreeAsync(
        BudgetVersion sourceVersion,
        BudgetVersion targetVersion,
        CancellationToken cancellationToken)
    {
        var tenantId = targetVersion.TenantId!.Value;
        var chapters = new List<ProjectChapter>();
        var subChapters = new List<ProjectSubChapter>();
        var items = new List<ProjectItem>();
        var resources = new List<ProjectItemResource>();

        foreach (var srcCh in sourceVersion.Chapters.OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal))
        {
            var ch = ProjectChapter.Create(
                tenantId,
                targetVersion.Id,
                srcCh.SourceCatalogChapterId,
                srcCh.Code,
                srcCh.Name,
                srcCh.Description,
                srcCh.SortOrder);
            chapters.Add(ch);

            foreach (var srcSub in srcCh.SubChapters.OrderBy(s => s.SortOrder).ThenBy(s => s.Code, StringComparer.Ordinal))
            {
                var sub = ProjectSubChapter.Create(
                    tenantId,
                    ch.Id,
                    srcSub.SourceCatalogSubChapterId,
                    ch.Code,
                    srcSub.Code,
                    srcSub.Name,
                    srcSub.Description,
                    srcSub.SortOrder);
                subChapters.Add(sub);

                foreach (var srcItem in srcSub.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Code, StringComparer.Ordinal))
                {
                    var item = ProjectItem.Create(
                        tenantId,
                        sub.Id,
                        srcItem.SourceCatalogItemId,
                        sub.Code,
                        srcItem.Code,
                        srcItem.Name,
                        srcItem.Unit,
                        srcItem.Quantity,
                        srcItem.TechnicalDescription,
                        srcItem.SortOrder,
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
                    items.Add(item);

                    foreach (var srcRes in srcItem.Resources.OrderBy(r => r.ResourceCode, StringComparer.Ordinal))
                    {
                        var res = ProjectItemResource.Create(
                            tenantId,
                            item.Id,
                            srcRes.SourceCatalogResourceId,
                            srcRes.ResourceCode,
                            srcRes.ResourceType,
                            srcRes.ResourceName,
                            srcRes.Unit,
                            srcRes.CurrencyCode,
                            srcRes.UnitPrice,
                            srcRes.Yield,
                            srcRes.WastePercentage);
                        resources.Add(res);
                    }
                }
            }
        }

        if (chapters.Count > 0)
        {
            await projectRepository.AddProjectChaptersAsync(chapters, cancellationToken).ConfigureAwait(false);
        }

        if (subChapters.Count > 0)
        {
            await projectRepository.AddProjectSubChaptersAsync(subChapters, cancellationToken).ConfigureAwait(false);
        }

        if (items.Count > 0)
        {
            await projectRepository.AddProjectItemsAsync(items, cancellationToken).ConfigureAwait(false);
        }

        if (resources.Count > 0)
        {
            await projectRepository.AddProjectItemResourcesAsync(resources, cancellationToken).ConfigureAwait(false);
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var clonedIndirects = sourceVersion.IndirectCostItems
            .OrderBy(i => i.ApplicationOrder)
            .ThenBy(i => i.Code, StringComparer.Ordinal)
            .Select(srcInd => IndirectCostItem.Create(
                tenantId,
                targetVersion.Id,
                srcInd.Code,
                srcInd.Category,
                srcInd.Description,
                srcInd.CalculationMode,
                srcInd.Value,
                srcInd.ApplicationOrder,
                nowUtc))
            .ToList();

        if (clonedIndirects.Count > 0)
        {
            await projectRepository.AddIndirectCostItemsAsync(clonedIndirects, cancellationToken).ConfigureAwait(false);
        }

        if (sourceVersion.ProfessionalFeeConfig is { } srcFee)
        {
            var clonedFee = ProfessionalFeeConfig.CreateDefault(tenantId, targetVersion.Id, nowUtc);
            clonedFee.Update(
                srcFee.FeeMode,
                srcFee.FeeBase,
                srcFee.FeeValue,
                srcFee.PensionContributionMode,
                srcFee.PensionContributionValue,
                srcFee.CollegeContributionMode,
                srcFee.CollegeContributionValue,
                srcFee.ClientGlobalIndirectLabel,
                srcFee.ShowFeesAndContributionsInClientView,
                nowUtc);
            await projectRepository.AddProfessionalFeeConfigAsync(clonedFee, cancellationToken).ConfigureAwait(false);
        }
    }

    private static BudgetVersion? SelectLatestVersion(IReadOnlyCollection<BudgetVersion> versions) =>
        versions
            .OrderByDescending(v => v.Type == BudgetVersionType.Base ? 1 : 0)
            .ThenByDescending(v => v.VersionNumber)
            .FirstOrDefault();

    private static OperationResult<T> ForbiddenNoTenant<T>() =>
        OperationResult.Failure<T>(
            OperationErrorKind.Forbidden,
            "Se requiere una sesión asociada a un estudio (Tenant) para gestionar proyectos.");

    private static OperationResult<T> ImmutableConflict<T>(BudgetVersion version) =>
        OperationResult.Failure<T>(
            OperationErrorKind.Conflict,
            $"La versión {version.VersionCode} se encuentra en estado {MapVersionStatus(version.Status)} y no admite modificaciones. Clone una nueva versión o cree un adicional.");

    private static string MapVersionType(BudgetVersionType type) =>
        type == BudgetVersionType.Base ? "BASE" : "ADICIONAL";

    private static string MapVersionStatus(BudgetVersionStatus status) => status switch
    {
        BudgetVersionStatus.Draft => "BORRADOR",
        BudgetVersionStatus.Issued => "EMITIDO",
        BudgetVersionStatus.Frozen => "CONGELADO",
        _ => "BORRADOR"
    };

    internal static ProjectDetailDto MapProjectDetail(Project project, BudgetVersion selectedVersion)
    {
        var versionSummaries = project.Versions
            .OrderBy(v => v.Type == BudgetVersionType.Base ? 0 : 1)
            .ThenBy(v => v.VersionNumber)
            .Select(v => new BudgetVersionSummaryDto(
                v.Id,
                v.VersionNumber,
                v.VersionCode,
                MapVersionType(v.Type),
                MapVersionStatus(v.Status),
                v.BaseVersionId,
                v.IssuedAtUtc,
                v.BaseCurrencyCode,
                v.SecondaryCurrencyCode,
                v.FrozenHashSha256,
                v.Id == selectedVersion.Id ? selectedVersion.CalculateDirectTotal() : v.CalculateDirectTotal(),
                v.CreatedAtUtc))
            .ToList();

        return new ProjectDetailDto(
            project.Id,
            project.Code,
            project.Name,
            project.Location,
            project.CoveredAreaM2,
            project.SemiCoveredAreaM2,
            project.ClientName,
            project.ClientTaxId,
            project.ClientAddress,
            project.ClientContact,
            project.ExecutionTermDays,
            project.OfferValidityDays,
            project.PaymentTerms,
            project.Exclusions,
            project.TechnicalNotes,
            project.CreatedAtUtc,
            versionSummaries,
            MapVersionDetail(selectedVersion));
    }

    private static BudgetVersionDetailDto MapVersionDetail(BudgetVersion version)
    {
        var chapters = version.Chapters
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Code, StringComparer.Ordinal)
            .Select(c =>
            {
                var subs = c.SubChapters
                    .OrderBy(s => s.SortOrder)
                    .ThenBy(s => s.Code, StringComparer.Ordinal)
                    .Select(s => new ProjectSubChapterDto(
                        s.Id,
                        s.ProjectChapterId,
                        s.Code,
                        s.Name,
                        s.Description,
                        s.SortOrder,
                        s.Items
                            .OrderBy(i => i.SortOrder)
                            .ThenBy(i => i.Code, StringComparer.Ordinal)
                            .Select(MapItem)
                            .ToList()))
                    .ToList();

                var chapterSubtotal = MoneyRounding.RoundAmount(
                    subs.SelectMany(s => s.Items).Sum(i => i.DirectSubtotal));

                return new ProjectChapterDto(
                    c.Id,
                    c.BudgetVersionId,
                    c.Code,
                    c.Name,
                    c.Description,
                    c.SortOrder,
                    chapterSubtotal,
                    subs);
            })
            .ToList();

        return new BudgetVersionDetailDto(
            version.Id,
            version.ProjectId,
            version.VersionNumber,
            version.VersionCode,
            MapVersionType(version.Type),
            MapVersionStatus(version.Status),
            version.BaseVersionId,
            version.IssuedAtUtc,
            version.BaseCurrencyCode,
            version.SecondaryCurrencyCode,
            version.FrozenHashSha256,
            version.CalculateDirectTotal(),
            version.CreatedAtUtc,
            chapters);
    }

    private static ProjectItemDto MapItem(ProjectItem item) =>
        new(
            item.Id,
            item.ProjectSubChapterId,
            item.SourceCatalogItemId,
            item.Code,
            item.Name,
            item.Unit,
            item.Quantity,
            item.TechnicalDescription,
            item.SortOrder,
            item.CalculateDirectUnitCost(),
            item.CalculateDirectSubtotal(),
            item.Resources
                .OrderBy(r => r.ResourceCode, StringComparer.Ordinal)
                .Select(MapResource)
                .ToList(),
            item.SourceReferenceCode,
            item.LaborTrade,
            item.CrewComposition,
            item.StandardLaborHoursPerUnit,
            item.LaborConditioningFactor,
            item.EffectiveLaborHoursPerUnit,
            item.LaborConditioningNotes,
            item.RequiredEquipmentNotes);

    private static ProjectItemResourceDto MapResource(ProjectItemResource resource) =>
        new(
            resource.Id,
            resource.SourceCatalogResourceId,
            resource.ResourceCode,
            resource.ResourceType.ToString(),
            resource.ResourceName,
            resource.Unit,
            resource.CurrencyCode,
            resource.UnitPrice,
            resource.Yield,
            resource.WastePercentage,
            resource.CalculateDirectCost());
}

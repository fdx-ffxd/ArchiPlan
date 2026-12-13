using ArchBudget.Application.Budget;
using ArchBudget.Application.Common;
using ArchBudget.Application.Projects;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Financials;

public sealed class FinancialsService(
    IProjectRepository projectRepository,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<ProfessionalBudgetSummaryDto>> GetProfessionalSummaryAsync(
        Guid projectId,
        Guid versionId,
        string? displayCurrency,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<ProfessionalBudgetSummaryDto>("Versión de presupuesto no encontrada.");
        }

        return GetProfessionalSummaryFromVersion(version, displayCurrency);
    }

    internal static OperationResult<ProfessionalBudgetSummaryDto> GetProfessionalSummaryFromVersion(
        BudgetVersion version,
        string? displayCurrency)
    {
        try
        {
            var summary = IndirectAndFeeCalculationEngine.Calculate(version, displayCurrency);
            return OperationResult.Success(MapProfessionalSummary(summary));
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ProfessionalBudgetSummaryDto>(OperationErrorKind.Validation, ex.Message);
        }
    }

    public async Task<OperationResult<ClientBudgetSummaryDto>> GetClientViewAsync(
        Guid projectId,
        Guid versionId,
        string? displayCurrency,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<ClientBudgetSummaryDto>("Versión de presupuesto no encontrada.");
        }

        try
        {
            var summary = IndirectAndFeeCalculationEngine.Calculate(version, displayCurrency);
            return OperationResult.Success(MapShieldedClientSummary(summary));
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ClientBudgetSummaryDto>(OperationErrorKind.Validation, ex.Message);
        }
    }

    public async Task<OperationResult<ProfessionalBudgetSummaryDto>> CreateIndirectCostItemAsync(
        Guid projectId,
        Guid versionId,
        CreateIndirectCostItemRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<ProfessionalBudgetSummaryDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<ProfessionalBudgetSummaryDto>(version);
        }

        var existingCodes = version.IndirectCostItems.Select(x => x.Code).ToList();
        var nowUtc = DateTimeOffset.UtcNow;

        IndirectCostItem newItem;
        try
        {
            var resolvedCode = string.IsNullOrWhiteSpace(request.Code)
                ? IndirectCostItem.NextCode(existingCodes)
                : IndirectCostItem.ValidateCode(request.Code);

            if (existingCodes.Contains(resolvedCode, StringComparer.Ordinal))
            {
                return OperationResult.Failure<ProfessionalBudgetSummaryDto>(
                    OperationErrorKind.Conflict,
                    $"Ya existe la línea de costo indirecto '{resolvedCode}' en la versión {version.VersionCode}.");
            }

            var category = IndirectCostItem.ParseCategory(request.Category);
            var mode = IndirectCostItem.ParseCalculationMode(request.CalculationMode);
            var order = request.ApplicationOrder > 0 ? request.ApplicationOrder : existingCodes.Count + 1;

            newItem = IndirectCostItem.Create(
                version.TenantId!.Value,
                version.Id,
                resolvedCode,
                category,
                request.Description,
                mode,
                request.Value,
                order,
                nowUtc);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<ProfessionalBudgetSummaryDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteFinancialMutationAsync(
            projectId,
            versionId,
            async ct =>
            {
                await projectRepository.AddIndirectCostItemsAsync([newItem], ct).ConfigureAwait(false);
                await projectRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        version.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "INDIRECT_COST_CREATED",
                        nameof(IndirectCostItem),
                        newItem.Id.ToString(),
                        $"Alta indirecto {newItem.Code} ({IndirectCostItem.ToCategoryCode(newItem.Category)}): {newItem.Description}.",
                        nowUtc),
                    ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<ProfessionalBudgetSummaryDto>> UpdateIndirectCostItemAsync(
        Guid projectId,
        Guid versionId,
        Guid itemId,
        UpdateIndirectCostItemRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<ProfessionalBudgetSummaryDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<ProfessionalBudgetSummaryDto>(version);
        }

        var item = version.IndirectCostItems.SingleOrDefault(x => x.Id == itemId);
        if (item is null)
        {
            return NotFound<ProfessionalBudgetSummaryDto>("Línea de costo indirecto no encontrada.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            var category = IndirectCostItem.ParseCategory(request.Category);
            var mode = IndirectCostItem.ParseCalculationMode(request.CalculationMode);
            item.Update(
                category,
                request.Description,
                mode,
                request.Value,
                request.ApplicationOrder > 0 ? request.ApplicationOrder : item.ApplicationOrder,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ProfessionalBudgetSummaryDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteFinancialMutationAsync(
            projectId,
            versionId,
            async ct =>
            {
                await projectRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        version.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "INDIRECT_COST_UPDATED",
                        nameof(IndirectCostItem),
                        item.Id.ToString(),
                        $"Actualización indirecto {item.Code}: {item.Description} ({item.Value:F4}).",
                        nowUtc),
                    ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<ProfessionalBudgetSummaryDto>> DeleteIndirectCostItemAsync(
        Guid projectId,
        Guid versionId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<ProfessionalBudgetSummaryDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<ProfessionalBudgetSummaryDto>(version);
        }

        var item = version.IndirectCostItems.SingleOrDefault(x => x.Id == itemId);
        if (item is null)
        {
            return NotFound<ProfessionalBudgetSummaryDto>("Línea de costo indirecto no encontrada.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var deletedCode = item.Code;

        return await ExecuteFinancialMutationAsync(
            projectId,
            versionId,
            async ct =>
            {
                projectRepository.RemoveIndirectCostItem(item);
                await projectRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        version.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "INDIRECT_COST_DELETED",
                        nameof(IndirectCostItem),
                        itemId.ToString(),
                        $"Baja indirecto {deletedCode} de la versión {version.VersionCode}.",
                        nowUtc),
                    ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<OperationResult<ProfessionalBudgetSummaryDto>> UpdateProfessionalFeeConfigAsync(
        Guid projectId,
        Guid versionId,
        UpdateProfessionalFeeConfigRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return NotFound<ProfessionalBudgetSummaryDto>("Versión de presupuesto no encontrada.");
        }

        if (!version.IsMutable)
        {
            return ImmutableConflict<ProfessionalBudgetSummaryDto>(version);
        }

        var nowUtc = DateTimeOffset.UtcNow;
        FeeCalculationMode feeMode;
        FeeCalculationBase feeBase;
        ContributionCalculationMode pensionMode;
        ContributionCalculationMode collegeMode;

        try
        {
            feeMode = ProfessionalFeeConfig.ParseFeeMode(request.FeeMode);
            feeBase = ProfessionalFeeConfig.ParseFeeBase(request.FeeBase);
            pensionMode = ProfessionalFeeConfig.ParseContributionMode(request.PensionContributionMode);
            collegeMode = ProfessionalFeeConfig.ParseContributionMode(request.CollegeContributionMode);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ProfessionalBudgetSummaryDto>(OperationErrorKind.Validation, ex.Message);
        }

        var createdNewConfig = version.ProfessionalFeeConfig is null;
        var config = version.ProfessionalFeeConfig
            ?? ProfessionalFeeConfig.CreateDefault(version.TenantId!.Value, version.Id, nowUtc);

        try
        {
            config.Update(
                feeMode,
                feeBase,
                request.FeeValue,
                pensionMode,
                request.PensionContributionValue,
                collegeMode,
                request.CollegeContributionValue,
                request.ClientGlobalIndirectLabel,
                request.ShowFeesAndContributionsInClientView,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ProfessionalBudgetSummaryDto>(OperationErrorKind.Validation, ex.Message);
        }

        return await ExecuteFinancialMutationAsync(
            projectId,
            versionId,
            async ct =>
            {
                if (createdNewConfig)
                {
                    version.AttachProfessionalFeeConfig(config);
                    await projectRepository.AddProfessionalFeeConfigAsync(config, ct).ConfigureAwait(false);
                }

                await projectRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        version.TenantId,
                        tenantContext.UserId,
                        tenantContext.UserEmail,
                        "PROFESSIONAL_FEES_UPDATED",
                        nameof(ProfessionalFeeConfig),
                        config.Id.ToString(),
                        $"Actualización honorarios ({request.FeeMode}/{request.FeeValue:F4}) y aportes en {version.VersionCode}.",
                        nowUtc),
                    ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<OperationResult<ProfessionalBudgetSummaryDto>> ExecuteFinancialMutationAsync(
        Guid projectId,
        Guid versionId,
        Func<CancellationToken, Task> mutateAsync,
        CancellationToken cancellationToken)
    {
        CalculatedFinancialSummary? recalculated = null;

        await projectRepository.ExecuteInTransactionAsync(
            async ct =>
            {
                await mutateAsync(ct).ConfigureAwait(false);
                await projectRepository.SaveChangesAsync(ct).ConfigureAwait(false);

                var reloaded = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, ct)
                    .ConfigureAwait(false);
                if (reloaded is not null)
                {
                    recalculated = IndirectAndFeeCalculationEngine.RecalculateAndApply(reloaded);
                    reloaded.Touch(DateTimeOffset.UtcNow);
                    await projectRepository.SaveChangesAsync(ct).ConfigureAwait(false);
                }
            },
            cancellationToken).ConfigureAwait(false);

        if (recalculated is null)
        {
            return NotFound<ProfessionalBudgetSummaryDto>("Versión de presupuesto no encontrada.");
        }

        return OperationResult.Success(MapProfessionalSummary(recalculated));
    }

    private static ProfessionalBudgetSummaryDto MapProfessionalSummary(CalculatedFinancialSummary s) =>
        new(
            BudgetTreeService.MapTree(s.DirectBudget),
            s.IndirectCostLines.Select(l => new IndirectCostItemDto(
                l.Id,
                l.Code,
                IndirectCostItem.ToCategoryCode(l.Category),
                l.Description,
                IndirectCostItem.ToModeCode(l.CalculationMode),
                l.Value,
                l.ApplicationOrder,
                l.BaseAmountAppliedPrimary,
                l.CalculatedAmountPrimary,
                l.CalculatedAmountSecondary,
                l.CumulativeSubtotalAfterPrimary)).ToList(),
            new ProfessionalFeeConfigDto(
                ProfessionalFeeConfig.ToFeeModeCode(s.FeeMode),
                ProfessionalFeeConfig.ToFeeBaseCode(s.FeeBase),
                s.FeeValue,
                ProfessionalFeeConfig.ToContributionModeCode(s.PensionContributionMode),
                s.PensionContributionValue,
                ProfessionalFeeConfig.ToContributionModeCode(s.CollegeContributionMode),
                s.CollegeContributionValue,
                s.ClientGlobalIndirectLabel,
                s.ShowFeesAndContributionsInClientView),
            s.DirectTotalPrimary,
            s.DirectTotalSecondary,
            s.IndirectTotalPrimary,
            s.IndirectTotalSecondary,
            s.WorkSubtotalPrimary,
            s.WorkSubtotalSecondary,
            s.ProfessionalFeesPrimary,
            s.ProfessionalFeesSecondary,
            s.PensionContributionPrimary,
            s.PensionContributionSecondary,
            s.CollegeContributionPrimary,
            s.CollegeContributionSecondary,
            s.TotalFeesAndContributionsPrimary,
            s.TotalFeesAndContributionsSecondary,
            s.GrandTotalPrimary,
            s.GrandTotalSecondary);

    private static ClientBudgetSummaryDto MapShieldedClientSummary(CalculatedFinancialSummary s)
    {
        var tree = s.DirectBudget;
        var clientGrandPrimary = s.ShowFeesAndContributionsInClientView
            ? s.GrandTotalPrimary
            : s.WorkSubtotalPrimary;
        var clientGrandSecondary = s.ShowFeesAndContributionsInClientView
            ? s.GrandTotalSecondary
            : s.WorkSubtotalSecondary;

        var globalIndirectIncidence = BudgetCalculationEngine.CalculateIncidencePercent(
            s.IndirectTotalPrimary,
            s.WorkSubtotalPrimary);

        var globalIndirect = new ClientGlobalIndirectCostItemDto(
            "IND-GLOBAL",
            s.ClientGlobalIndirectLabel,
            s.IndirectTotalPrimary,
            s.IndirectTotalSecondary,
            globalIndirectIncidence);

        var feesAndContrib = s.ShowFeesAndContributionsInClientView
            ? new ClientFeesAndContributionsDto(
                s.ProfessionalFeesPrimary,
                s.ProfessionalFeesSecondary,
                s.PensionContributionPrimary,
                s.PensionContributionSecondary,
                s.CollegeContributionPrimary,
                s.CollegeContributionSecondary,
                s.TotalFeesAndContributionsPrimary,
                s.TotalFeesAndContributionsSecondary)
            : null;

        var clientChapters = tree.Chapters.Select(c => new ClientBudgetChapterDto(
            c.ChapterId,
            c.Code,
            c.Name,
            c.Description,
            c.ChapterDirectTotal,
            c.ChapterDirectTotalSecondary,
            c.IncidencePercent,
            c.SubChapters.Select(sc => new ClientBudgetSubChapterDto(
                sc.SubChapterId,
                sc.Code,
                sc.Name,
                sc.Description,
                sc.SubChapterDirectTotal,
                sc.SubChapterDirectTotalSecondary,
                sc.IncidencePercent,
                sc.Items.Select(i => new ClientBudgetItemDto(
                    i.ItemId,
                    i.Code,
                    i.Name,
                    i.Unit,
                    i.TakeoffQuantity,
                    i.TechnicalDescription,
                    i.ItemDirectUnitCost,
                    i.ItemDirectUnitCostSecondary,
                    i.ItemDirectTotal,
                    i.ItemDirectTotalSecondary,
                    i.IncidencePercent)).ToList())).ToList())).ToList();

        return new ClientBudgetSummaryDto(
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
            tree.AppliedExchangeRateValue,
            tree.AppliedExchangeRateDate,
            tree.AppliedExchangeRateType,
            s.DirectTotalPrimary,
            s.DirectTotalSecondary,
            globalIndirect,
            s.WorkSubtotalPrimary,
            s.WorkSubtotalSecondary,
            feesAndContrib,
            clientGrandPrimary,
            clientGrandSecondary,
            clientChapters);
    }

    private static OperationResult<T> NotFound<T>(string message) =>
        OperationResult.Failure<T>(OperationErrorKind.NotFound, message);

    private static OperationResult<T> ImmutableConflict<T>(BudgetVersion version) =>
        OperationResult.Failure<T>(
            OperationErrorKind.Conflict,
            $"La versión {version.VersionCode} es inmutable y no admite modificaciones de indirectos ni honorarios.");
}

using ArchBudget.Application.Common;
using ArchBudget.Application.Projects;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Procurement;

public sealed class ResourceExplosionService(IProjectRepository projectRepository)
{
    public async Task<OperationResult<ResourceExplosionDto>> GetResourceExplosionAsync(
        Guid projectId,
        Guid versionId,
        string? resourceTypeFilter,
        CancellationToken cancellationToken)
    {
        ResourceType? parsedFilter;
        try
        {
            parsedFilter = ResourceExplosionEngine.ParseResourceTypeFilter(resourceTypeFilter);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ResourceExplosionDto>(OperationErrorKind.Validation, ex.Message);
        }

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<ResourceExplosionDto>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        return GetResourceExplosionFromVersion(version, parsedFilter);
    }

    internal static OperationResult<ResourceExplosionDto> GetResourceExplosionFromVersion(
        BudgetVersion version,
        string? resourceTypeFilter)
    {
        ResourceType? parsedFilter;
        try
        {
            parsedFilter = ResourceExplosionEngine.ParseResourceTypeFilter(resourceTypeFilter);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ResourceExplosionDto>(OperationErrorKind.Validation, ex.Message);
        }

        return GetResourceExplosionFromVersion(version, parsedFilter);
    }

    private static OperationResult<ResourceExplosionDto> GetResourceExplosionFromVersion(
        BudgetVersion version,
        ResourceType? parsedFilter)
    {
        var result = ResourceExplosionEngine.Explode(version, parsedFilter);

        return OperationResult.Success(new ResourceExplosionDto(
            result.BudgetVersionId,
            result.ProjectId,
            result.VersionCode,
            result.Status switch
            {
                BudgetVersionStatus.Draft => "BORRADOR",
                BudgetVersionStatus.Issued => "EMITIDO",
                BudgetVersionStatus.Frozen => "CONGELADO",
                _ => "BORRADOR"
            },
            result.BaseCurrencyCode,
            result.SecondaryCurrencyCode,
            result.AppliedExchangeRateValue,
            result.AppliedExchangeRateDate,
            result.AppliedExchangeRateType,
            result.MaterialsTotalBase,
            result.MaterialsTotalSecondary,
            result.LaborTotalBase,
            result.LaborTotalSecondary,
            result.LaborTotalQuantity,
            result.EquipmentTotalBase,
            result.EquipmentTotalSecondary,
            result.SubcontractTotalBase,
            result.SubcontractTotalSecondary,
            result.ProjectDirectTotalBase,
            result.ProjectDirectTotalSecondary,
            result.ExplodedTotalBase,
            result.ExplodedTotalSecondary,
            result.Resources.Select(r => new ExplodedResourceDto(
                r.ResourceCode,
                r.ResourceType.ToString(),
                r.ResourceName,
                r.Unit,
                r.NetQuantity,
                r.WasteQuantity,
                r.GrossQuantity,
                r.WeightedUnitPriceBase,
                r.TotalCostBase,
                r.TotalCostSecondary,
                r.IncidencePercent,
                r.CumulativeIncidencePercent,
                r.AbcClass,
                r.Participations.Select(p => new ExplodedResourceParticipationDto(
                    p.ItemId,
                    p.ItemCode,
                    p.ItemName,
                    p.ItemUnit,
                    p.ItemTakeoffQuantity,
                    p.ConsumptionPerUnit,
                    p.TheoreticalWastePercent,
                    p.NetQuantity,
                    p.WasteQuantity,
                    p.GrossQuantity,
                    p.NativeCurrencyCode,
                    p.NativeUnitPrice,
                    p.UnitPriceInBaseCurrency,
                    p.CostBase,
                    p.CostSecondary)).ToList())).ToList()));
    }
}

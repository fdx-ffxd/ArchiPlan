using ArchBudget.Application.Financials;

namespace ArchBudget.WebApi.Endpoints;

internal static class FinancialsEndpoints
{
    public static void MapFinancialsEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/projects/{projectId:guid}/versions/{versionId:guid}")
            .RequireAuthorization();

        group.MapGet("/professional-summary", async (
            Guid projectId,
            Guid versionId,
            string? displayCurrency,
            FinancialsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetProfessionalSummaryAsync(
                projectId,
                versionId,
                displayCurrency,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapGet("/client-view", async (
            Guid projectId,
            Guid versionId,
            string? displayCurrency,
            FinancialsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetClientViewAsync(
                projectId,
                versionId,
                displayCurrency,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/indirect-costs", async (
            Guid projectId,
            Guid versionId,
            CreateIndirectCostItemRequest request,
            FinancialsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateIndirectCostItemAsync(
                projectId,
                versionId,
                request,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                summary => Results.Created($"/api/projects/{projectId}/versions/{versionId}/professional-summary", summary));
        });

        group.MapPut("/indirect-costs/{itemId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid itemId,
            UpdateIndirectCostItemRequest request,
            FinancialsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateIndirectCostItemAsync(
                projectId,
                versionId,
                itemId,
                request,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapDelete("/indirect-costs/{itemId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid itemId,
            FinancialsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteIndirectCostItemAsync(
                projectId,
                versionId,
                itemId,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPut("/professional-fees", async (
            Guid projectId,
            Guid versionId,
            UpdateProfessionalFeeConfigRequest request,
            FinancialsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateProfessionalFeeConfigAsync(
                projectId,
                versionId,
                request,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });
    }
}

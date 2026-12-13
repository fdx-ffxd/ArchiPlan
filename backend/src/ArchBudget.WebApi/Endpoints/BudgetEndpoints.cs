using ArchBudget.Application.Budget;

namespace ArchBudget.WebApi.Endpoints;

internal static class BudgetEndpoints
{
    public static void MapBudgetEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/projects/{projectId:guid}/versions/{versionId:guid}")
            .RequireAuthorization();

        group.MapGet("/tree", async (
            Guid projectId,
            Guid versionId,
            string? displayCurrency,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.GetCalculatedTreeAsync(
                projectId,
                versionId,
                cancellationToken,
                displayCurrency)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/chapters", async (
            Guid projectId,
            Guid versionId,
            CreateProjectChapterRequest request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.CreateChapterAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, tree => Results.Created($"/api/projects/{projectId}/versions/{versionId}/tree", tree));
        });

        group.MapPut("/chapters/{chapterId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid chapterId,
            UpdateProjectChapterRequest request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.UpdateChapterAsync(projectId, versionId, chapterId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapDelete("/chapters/{chapterId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid chapterId,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.DeleteChapterAsync(projectId, versionId, chapterId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/chapters/{chapterId:guid}/subchapters", async (
            Guid projectId,
            Guid versionId,
            Guid chapterId,
            CreateProjectSubChapterRequest request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.CreateSubChapterAsync(projectId, versionId, chapterId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, tree => Results.Created($"/api/projects/{projectId}/versions/{versionId}/tree", tree));
        });

        group.MapPut("/subchapters/{subChapterId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid subChapterId,
            UpdateProjectSubChapterRequest request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.UpdateSubChapterAsync(projectId, versionId, subChapterId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapDelete("/subchapters/{subChapterId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid subChapterId,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.DeleteSubChapterAsync(projectId, versionId, subChapterId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/subchapters/{subChapterId:guid}/items", async (
            Guid projectId,
            Guid versionId,
            Guid subChapterId,
            CreateProjectItemRequest request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.CreateItemAsync(projectId, versionId, subChapterId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, tree => Results.Created($"/api/projects/{projectId}/versions/{versionId}/tree", tree));
        });

        group.MapPut("/items/{itemId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid itemId,
            UpdateBudgetItemRequest request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.UpdateItemAsync(projectId, versionId, itemId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapDelete("/items/{itemId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid itemId,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.DeleteItemAsync(projectId, versionId, itemId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/items/{itemId:guid}/resources", async (
            Guid projectId,
            Guid versionId,
            Guid itemId,
            CreateProjectItemResourceRequest request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.AddItemResourceAsync(projectId, versionId, itemId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, tree => Results.Created($"/api/projects/{projectId}/versions/{versionId}/tree", tree));
        });

        group.MapPut("/items/{itemId:guid}/resources/{resourceId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid itemId,
            Guid resourceId,
            UpdateBudgetItemResourceRequest request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.UpdateItemResourceAsync(projectId, versionId, itemId, resourceId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapDelete("/items/{itemId:guid}/resources/{resourceId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid itemId,
            Guid resourceId,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.DeleteItemResourceAsync(projectId, versionId, itemId, resourceId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/items/{itemId:guid}/sync-labor-hours", async (
            Guid projectId,
            Guid versionId,
            Guid itemId,
            SyncItemLaborHoursRequest? request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.SyncItemLaborHoursAsync(projectId, versionId, itemId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/import-from-catalog", async (
            Guid projectId,
            Guid versionId,
            ImportFromCatalogRequest request,
            BudgetTreeService budgetService,
            CancellationToken cancellationToken) =>
        {
            var result = await budgetService.ImportFromCatalogAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });
    }
}

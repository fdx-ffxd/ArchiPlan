using System.Text;
using ArchBudget.Application.Catalog;

namespace ArchBudget.WebApi.Endpoints;

internal static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/catalog").RequireAuthorization();

        group.MapGet("/templates", async (
            string? scope,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.GetTemplatesAsync(scope, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapGet("/templates/{templateId:guid}/tree", async (
            Guid templateId,
            string? search,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.GetTemplateTreeAsync(templateId, search, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapGet("/resources", async (
            string? scope,
            string? type,
            string? search,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.GetResourcesAsync(scope, type, search, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/chapters", async (
            CreateChapterRequest request,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.CreateChapterAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                chapter => Results.Created($"/api/catalog/chapters/{chapter.Id}", chapter));
        });

        group.MapPut("/chapters/{id:guid}", async (
            Guid id,
            UpdateChapterRequest request,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.UpdateChapterAsync(id, request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/subchapters", async (
            CreateSubChapterRequest request,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.CreateSubChapterAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                sub => Results.Created($"/api/catalog/subchapters/{sub.Id}", sub));
        });

        group.MapPut("/subchapters/{id:guid}", async (
            Guid id,
            UpdateSubChapterRequest request,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.UpdateSubChapterAsync(id, request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/items", async (
            CreateCatalogItemRequest request,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.CreateItemAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                item => Results.Created($"/api/catalog/items/{item.Id}", item));
        });

        group.MapPut("/items/{id:guid}", async (
            Guid id,
            UpdateCatalogItemRequest request,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.UpdateItemAsync(id, request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/items/{itemId:guid}/resources", async (
            Guid itemId,
            UpsertItemResourceRequest request,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.UpsertItemResourceAsync(itemId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapDelete("/items/{itemId:guid}/resources/{itemResourceId:guid}", async (
            Guid itemId,
            Guid itemResourceId,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.DeleteItemResourceAsync(itemId, itemResourceId, cancellationToken)
                .ConfigureAwait(false);
            return result.IsSuccess ? Results.NoContent() : ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/resources", async (
            CreateResourceRequest request,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.CreateResourceAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                resource => Results.Created($"/api/catalog/resources/{resource.Id}", resource));
        });

        group.MapPut("/resources/{id:guid}", async (
            Guid id,
            UpdateResourceRequest request,
            CatalogService catalogService,
            CancellationToken cancellationToken) =>
        {
            var result = await catalogService.UpdateResourceAsync(id, request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapGet("/export/json", async (
            string? scope,
            CatalogImportExportService importExportService,
            CancellationToken cancellationToken) =>
        {
            var result = await importExportService.ExportJsonAsync(scope, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/import/json", async (
            CatalogImportJsonRequest request,
            CatalogImportExportService importExportService,
            CancellationToken cancellationToken) =>
        {
            var result = await importExportService.ImportJsonAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapGet("/export/sql", async (
            string? scope,
            CatalogImportExportService importExportService,
            CancellationToken cancellationToken) =>
        {
            var result = await importExportService.ExportSqlAsync(scope, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                script => Results.Text(script, "text/plain", Encoding.UTF8));
        });

        group.MapPost("/import/sql-batch", async (
            CatalogImportSqlBatchRequest request,
            CatalogImportExportService importExportService,
            CancellationToken cancellationToken) =>
        {
            var result = await importExportService.ImportSqlBatchAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });
    }
}

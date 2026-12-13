using ArchBudget.Application.Economics;

namespace ArchBudget.WebApi.Endpoints;

internal static class EconomicsEndpoints
{
    public static void MapEconomicsEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/economics").RequireAuthorization();

        group.MapGet("/exchange-rates", async (
            string? baseCurrency,
            string? quoteCurrency,
            string? rateType,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetExchangeRatesAsync(baseCurrency, quoteCurrency, rateType, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/exchange-rates", async (
            CreateExchangeRateRequest request,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateExchangeRateAsync(request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, fx => Results.Created($"/api/economics/exchange-rates/{fx.Id}", fx));
        });

        group.MapPut("/exchange-rates/{id:guid}", async (
            Guid id,
            UpdateExchangeRateRequest request,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateExchangeRateAsync(id, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapDelete("/exchange-rates/{id:guid}", async (
            Guid id,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteExchangeRateAsync(id, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, _ => Results.NoContent());
        });

        group.MapGet("/indices", async (
            string? indexType,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetPriceIndicesAsync(indexType, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/indices", async (
            CreatePriceIndexRequest request,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreatePriceIndexAsync(request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, idx => Results.Created($"/api/economics/indices/{idx.Id}", idx));
        });

        group.MapPut("/indices/{id:guid}", async (
            Guid id,
            UpdatePriceIndexRequest request,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdatePriceIndexAsync(id, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapDelete("/indices/{id:guid}", async (
            Guid id,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeletePriceIndexAsync(id, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, _ => Results.NoContent());
        });

        group.MapGet("/export/json", async (
            string? scope,
            EconomicTransferService transferService,
            CancellationToken cancellationToken) =>
        {
            var result = await transferService.ExportJsonAsync(scope, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/import/json", async (
            EconomicImportJsonRequest request,
            EconomicTransferService transferService,
            CancellationToken cancellationToken) =>
        {
            var result = await transferService.ImportJsonAsync(request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapGet("/export/sql", async (
            string? scope,
            EconomicTransferService transferService,
            CancellationToken cancellationToken) =>
        {
            var result = await transferService.ExportSqlAsync(scope, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, sql => Results.Text(sql, "text/plain; charset=utf-8"));
        });

        group.MapPost("/import/sql-batch", async (
            EconomicImportSqlRequest request,
            EconomicTransferService transferService,
            CancellationToken cancellationToken) =>
        {
            var result = await transferService.ImportSqlBatchAsync(request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        var versionGroup = routes.MapGroup("/api/projects/{projectId:guid}/versions/{versionId:guid}")
            .RequireAuthorization();

        versionGroup.MapPut("/exchange-rate", async (
            Guid projectId,
            Guid versionId,
            AssignVersionExchangeRateRequest request,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.AssignExchangeRateToVersionAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        versionGroup.MapPost("/indexation", async (
            Guid projectId,
            Guid versionId,
            ApplyIndexationRequest request,
            EconomicsService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.EvaluateOrApplyIndexationAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });
    }
}

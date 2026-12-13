using ArchBudget.Application.Execution;

namespace ArchBudget.WebApi.Endpoints;

internal static class ExecutionEndpoints
{
    public static void MapExecutionEndpoints(this IEndpointRouteBuilder routes)
    {
        var expensesGroup = routes.MapGroup("/api/projects/{projectId:guid}/actual-expenses")
            .RequireAuthorization();

        expensesGroup.MapGet("/", async (
            Guid projectId,
            Guid? versionId,
            Guid? itemId,
            ActualExecutionService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetExpensesAsync(projectId, versionId, itemId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        expensesGroup.MapPost("/", async (
            Guid projectId,
            CreateActualExpenseRequest request,
            ActualExecutionService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateExpenseAsync(projectId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                expense => Results.Created($"/api/projects/{projectId}/actual-expenses/{expense.Id}", expense));
        });

        expensesGroup.MapPut("/{expenseId:guid}", async (
            Guid projectId,
            Guid expenseId,
            UpdateActualExpenseRequest request,
            ActualExecutionService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateExpenseAsync(projectId, expenseId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        expensesGroup.MapDelete("/{expenseId:guid}", async (
            Guid projectId,
            Guid expenseId,
            ActualExecutionService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteExpenseAsync(projectId, expenseId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, _ => Results.NoContent());
        });

        routes.MapGet(
            "/api/projects/{projectId:guid}/versions/{versionId:guid}/variance-report",
            async (
                Guid projectId,
                Guid versionId,
                ActualExecutionService service,
                CancellationToken cancellationToken) =>
            {
                var result = await service.GetVarianceReportAsync(projectId, versionId, cancellationToken)
                    .ConfigureAwait(false);
                return ResultMapper.ToHttpResult(result);
            })
            .RequireAuthorization();
    }
}

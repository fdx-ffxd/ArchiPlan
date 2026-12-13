using ArchBudget.Application.Planning;

namespace ArchBudget.WebApi.Endpoints;

internal static class PlanningEndpoints
{
    public static void MapPlanningEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/projects/{projectId:guid}/versions/{versionId:guid}")
            .RequireAuthorization();

        group.MapGet("/gantt", async (
            Guid projectId,
            Guid versionId,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetGanttAsync(projectId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPut("/gantt/calendar", async (
            Guid projectId,
            Guid versionId,
            UpdateWorkCalendarRequest request,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateWorkCalendarAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/gantt/recalculate", async (
            Guid projectId,
            Guid versionId,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.RecalculateScheduleAsync(projectId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/gantt/reset-default-dependencies", async (
            Guid projectId,
            Guid versionId,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.ResetDefaultDependenciesAsync(projectId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/gantt", async (
            Guid projectId,
            Guid versionId,
            CreateScheduleTaskRequest request,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateTaskAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                task => Results.Created(
                    $"/api/projects/{projectId}/versions/{versionId}/gantt/{task.Id}",
                    task));
        });

        group.MapPut("/gantt/{taskId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid taskId,
            UpdateScheduleTaskRequest request,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateTaskAsync(projectId, versionId, taskId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPut("/gantt/tasks/{taskId:guid}/crew", async (
            Guid projectId,
            Guid versionId,
            Guid taskId,
            UpdateTaskCrewRequest request,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateTaskCrewAsync(projectId, versionId, taskId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPut("/gantt/tasks/{taskId:guid}/dependencies", async (
            Guid projectId,
            Guid versionId,
            Guid taskId,
            UpdateTaskDependenciesRequest request,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateTaskDependenciesAsync(projectId, versionId, taskId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapDelete("/gantt/{taskId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid taskId,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteTaskAsync(projectId, versionId, taskId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, _ => Results.NoContent());
        });

        group.MapPost("/gantt/autogenerate", async (
            Guid projectId,
            Guid versionId,
            AutoGenerateGanttRequest request,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.AutoGenerateFromBudgetAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/gantt/holidays", async (
            Guid projectId,
            Guid versionId,
            CreateProjectWorkHolidayRequest request,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateHolidayAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                holiday => Results.Created(
                    $"/api/projects/{projectId}/holidays/{holiday.Id}",
                    holiday));
        });

        group.MapDelete("/gantt/holidays/{holidayId:guid}", async (
            Guid projectId,
            Guid versionId,
            Guid holidayId,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteHolidayAsync(projectId, holidayId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, _ => Results.NoContent());
        });

        group.MapGet("/investment-curve", async (
            Guid projectId,
            Guid versionId,
            string? currency,
            string? indexType,
            string? basePeriod,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetInvestmentCurveAsync(
                projectId,
                versionId,
                currency,
                indexType,
                basePeriod,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        var projectHolidays = routes.MapGroup("/api/projects/{projectId:guid}/holidays")
            .RequireAuthorization();

        projectHolidays.MapGet("/", async (
            Guid projectId,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetHolidaysAsync(projectId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        projectHolidays.MapPost("/", async (
            Guid projectId,
            Guid? versionId,
            CreateProjectWorkHolidayRequest request,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateHolidayAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                holiday => Results.Created(
                    $"/api/projects/{projectId}/holidays/{holiday.Id}",
                    holiday));
        });

        projectHolidays.MapDelete("/{holidayId:guid}", async (
            Guid projectId,
            Guid holidayId,
            Guid? versionId,
            PlanningService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.DeleteHolidayAsync(projectId, holidayId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result, _ => Results.NoContent());
        });
    }
}

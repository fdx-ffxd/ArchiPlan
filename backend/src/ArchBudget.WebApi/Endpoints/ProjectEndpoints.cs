using ArchBudget.Application.Projects;

namespace ArchBudget.WebApi.Endpoints;

internal static class ProjectEndpoints
{
    public static void MapProjectEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/projects").RequireAuthorization();

        group.MapGet("", async (
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.GetProjectsAsync(cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("", async (
            CreateProjectRequest request,
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.CreateProjectAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                project => Results.Created($"/api/projects/{project.Id}", project));
        });

        group.MapGet("/{projectId:guid}", async (
            Guid projectId,
            Guid? versionId,
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.GetProjectDetailAsync(projectId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPut("/{projectId:guid}", async (
            Guid projectId,
            UpdateProjectRequest request,
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.UpdateProjectAsync(projectId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/{projectId:guid}/versions/{versionId:guid}/clone-presets", async (
            Guid projectId,
            Guid versionId,
            ClonePresetsRequest request,
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.ClonePresetsIntoVersionAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/{projectId:guid}/versions/{versionId:guid}/issue", async (
            Guid projectId,
            Guid versionId,
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.IssueVersionAsync(projectId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/{projectId:guid}/versions/{versionId:guid}/freeze", async (
            Guid projectId,
            Guid versionId,
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.FreezeVersionAsync(projectId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/{projectId:guid}/versions/next", async (
            Guid projectId,
            CreateNextVersionRequest request,
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.CreateNextVersionAsync(projectId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                version => Results.Created($"/api/projects/{projectId}?versionId={version.Id}", version));
        });

        group.MapPost("/{projectId:guid}/versions/additional", async (
            Guid projectId,
            CreateAdditionalVersionRequest request,
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.CreateAdditionalVersionAsync(projectId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                version => Results.Created($"/api/projects/{projectId}?versionId={version.Id}", version));
        });

        group.MapPost("/{projectId:guid}/versions/{versionId:guid}/sync-catalog-prices", async (
            Guid projectId,
            Guid versionId,
            SyncCatalogPricesRequest request,
            ProjectService projectService,
            CancellationToken cancellationToken) =>
        {
            var result = await projectService.SyncCatalogPricesAsync(projectId, versionId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });
    }
}

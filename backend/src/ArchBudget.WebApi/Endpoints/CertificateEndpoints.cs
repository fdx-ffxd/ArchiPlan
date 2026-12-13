using ArchBudget.Application.Certificates;

namespace ArchBudget.WebApi.Endpoints;

internal static class CertificateEndpoints
{
    public static void MapCertificateEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/projects/{projectId:guid}/certificates")
            .RequireAuthorization();

        group.MapGet("/", async (
            Guid projectId,
            CertificateService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetCertificatesAsync(projectId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/", async (
            Guid projectId,
            CreateCertificateRequest request,
            CertificateService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateCertificateAsync(projectId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                cert => Results.Created($"/api/projects/{projectId}/certificates/{cert.Id}", cert));
        });

        group.MapPut("/{certId:guid}", async (
            Guid projectId,
            Guid certId,
            UpdateCertificateRequest request,
            CertificateService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateCertificateAsync(projectId, certId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/{certId:guid}/issue", async (
            Guid projectId,
            Guid certId,
            CertificateService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.IssueCertificateAsync(projectId, certId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapPost("/{certId:guid}/void", async (
            Guid projectId,
            Guid certId,
            VoidCertificateRequest? request,
            CertificateService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.VoidCertificateAsync(projectId, certId, request, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        group.MapGet("/{certId:guid}/triplicate-payload", async (
            Guid projectId,
            Guid certId,
            CertificateService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetTriplicatePayloadAsync(projectId, certId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        });

        routes.MapGet(
            "/api/projects/{projectId:guid}/versions/{versionId:guid}/certifiable-items",
            async (
                Guid projectId,
                Guid versionId,
                CertificateService service,
                CancellationToken cancellationToken) =>
            {
                var result = await service.GetCertifiableItemsAsync(projectId, versionId, cancellationToken)
                    .ConfigureAwait(false);
                return ResultMapper.ToHttpResult(result);
            })
            .RequireAuthorization();
    }
}

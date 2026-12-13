using ArchBudget.Application.Exports;
using Microsoft.AspNetCore.Mvc;

namespace ArchBudget.WebApi.Endpoints;

internal static class ExportEndpoints
{
    public static void MapExportEndpoints(this IEndpointRouteBuilder routes)
    {
        var projectGroup = routes.MapGroup("/api/projects/{projectId:guid}")
            .RequireAuthorization();

        projectGroup.MapGet("/versions/{versionId:guid}/export/pdf-client", async (
            Guid projectId,
            Guid versionId,
            ExportService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.ExportClientBudgetPdfAsync(projectId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                file => Results.File(file.Content, file.ContentType, file.FileName));
        });

        projectGroup.MapGet("/versions/{versionId:guid}/export/pdf-professional", async (
            Guid projectId,
            Guid versionId,
            ExportService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.ExportProfessionalBudgetPdfAsync(projectId, versionId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                file => Results.File(file.Content, file.ContentType, file.FileName));
        });

        projectGroup.MapGet("/certificates/{certificateId:guid}/export/pdf-triplicate", async (
            Guid projectId,
            Guid certificateId,
            ExportService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.ExportTriplicateCertificatePdfAsync(projectId, certificateId, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                file => Results.File(file.Content, file.ContentType, file.FileName));
        });

        projectGroup.MapGet("/versions/{versionId:guid}/export/excel", async (
            Guid projectId,
            Guid versionId,
            [FromQuery] string? indexType,
            [FromQuery] string? basePeriod,
            ExportService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.ExportProfessionalExcelAsync(
                projectId,
                versionId,
                indexType,
                basePeriod,
                cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(
                result,
                file => Results.File(file.Content, file.ContentType, file.FileName));
        });
    }
}

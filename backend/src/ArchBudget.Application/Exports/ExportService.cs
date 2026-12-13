using ArchBudget.Application.Certificates;
using ArchBudget.Application.Common;
using ArchBudget.Application.Execution;
using ArchBudget.Application.Financials;
using ArchBudget.Application.Planning;
using ArchBudget.Application.Procurement;
using ArchBudget.Application.Projects;

namespace ArchBudget.Application.Exports;

public sealed class ExportService(
    IProjectRepository projectRepository,
    ProjectService projectService,
    StudioProfileService studioProfileService,
    FinancialsService financialsService,
    ActualExecutionService actualExecutionService,
    PlanningService planningService,
    CertificateService certificateService,
    IDocumentExportGenerator documentExportGenerator)
{
    private const string PdfContentType = "application/pdf";
    private const string ExcelContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public async Task<OperationResult<ExportFileResult>> ExportClientBudgetPdfAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var projectResult = await projectService.GetProjectDetailAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (!projectResult.IsSuccess || projectResult.Value is null)
        {
            return OperationResult.Failure<ExportFileResult>(
                projectResult.ErrorKind,
                projectResult.ErrorMessage ?? "Proyecto o versión no encontrados.");
        }

        // Uses STRICTLY the shielded ClientBudgetSummaryDto (never exposes APUs or internal indirect items)
        var clientResult = await financialsService.GetClientViewAsync(projectId, versionId, null, cancellationToken)
            .ConfigureAwait(false);
        if (!clientResult.IsSuccess || clientResult.Value is null)
        {
            return OperationResult.Failure<ExportFileResult>(
                clientResult.ErrorKind,
                clientResult.ErrorMessage ?? "No se pudo obtener el presupuesto de cliente.");
        }

        var projectEntity = await projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        var (studio, logo) = await LoadStudioAndLogoAsync(projectEntity?.TenantId, cancellationToken)
            .ConfigureAwait(false);

        var bytes = documentExportGenerator.GenerateClientBudgetPdf(
            new ClientPdfExportPayload(
                studio,
                logo,
                projectResult.Value,
                clientResult.Value,
                DateTimeOffset.UtcNow));

        var fileName = SanitizeFileName(
            $"ArchiPlan_{projectResult.Value.Code}_{clientResult.Value.VersionCode}_Presupuesto_Cliente.pdf");

        return OperationResult.Success(new ExportFileResult(bytes, PdfContentType, fileName));
    }

    public async Task<OperationResult<ExportFileResult>> ExportProfessionalBudgetPdfAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var dataResult = await LoadProfessionalDatasetAsync(projectId, versionId, indexType: null, basePeriod: null, cancellationToken)
            .ConfigureAwait(false);
        if (!dataResult.IsSuccess || dataResult.Value is null)
        {
            return OperationResult.Failure<ExportFileResult>(
                dataResult.ErrorKind,
                dataResult.ErrorMessage ?? "No se pudo preparar la información profesional del presupuesto.");
        }

        var (studio, logo, project, prof, explosion, variance, curve, gantt) = dataResult.Value;
        var bytes = documentExportGenerator.GenerateProfessionalBudgetPdf(
            new ProfessionalPdfExportPayload(
                studio,
                logo,
                project,
                prof,
                explosion,
                variance,
                curve,
                DateTimeOffset.UtcNow,
                gantt));

        var fileName = SanitizeFileName(
            $"ArchiPlan_{project.Code}_{prof.DirectBudget.VersionCode}_Presupuesto_Profesional.pdf");

        return OperationResult.Success(new ExportFileResult(bytes, PdfContentType, fileName));
    }

    public async Task<OperationResult<ExportFileResult>> ExportTriplicateCertificatePdfAsync(
        Guid projectId,
        Guid certificateId,
        CancellationToken cancellationToken)
    {
        var triplicateResult = await certificateService
            .GetTriplicatePayloadAsync(projectId, certificateId, cancellationToken)
            .ConfigureAwait(false);
        if (!triplicateResult.IsSuccess || triplicateResult.Value is null)
        {
            return OperationResult.Failure<ExportFileResult>(
                triplicateResult.ErrorKind,
                triplicateResult.ErrorMessage ?? "Certificado no encontrado.");
        }

        var projectEntity = await projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        var (studio, logo) = await LoadStudioAndLogoAsync(projectEntity?.TenantId, cancellationToken)
            .ConfigureAwait(false);

        var bytes = documentExportGenerator.GenerateTriplicateCertificatePdf(
            new TriplicateCertificatePdfPayload(
                studio,
                logo,
                triplicateResult.Value,
                DateTimeOffset.UtcNow));

        var fileName = SanitizeFileName(
            $"ArchiPlan_{triplicateResult.Value.ProjectCode}_{triplicateResult.Value.Certificate.CertificateNumber}_Triplicado.pdf");

        return OperationResult.Success(new ExportFileResult(bytes, PdfContentType, fileName));
    }

    public async Task<OperationResult<ExportFileResult>> ExportProfessionalExcelAsync(
        Guid projectId,
        Guid versionId,
        string? indexType,
        string? basePeriod,
        CancellationToken cancellationToken)
    {
        var dataResult = await LoadProfessionalDatasetAsync(projectId, versionId, indexType, basePeriod, cancellationToken)
            .ConfigureAwait(false);
        if (!dataResult.IsSuccess || dataResult.Value is null)
        {
            return OperationResult.Failure<ExportFileResult>(
                dataResult.ErrorKind,
                dataResult.ErrorMessage ?? "No se pudo preparar la planilla profesional Excel.");
        }

        var (studio, _, project, prof, explosion, variance, curve, gantt) = dataResult.Value;
        var bytes = documentExportGenerator.GenerateProfessionalExcel(
            new ProfessionalExcelExportPayload(
                studio,
                project,
                prof,
                explosion,
                variance,
                curve,
                DateTimeOffset.UtcNow,
                gantt));

        var fileName = SanitizeFileName(
            $"ArchiPlan_{project.Code}_{prof.DirectBudget.VersionCode}_Presupuesto_Profesional.xlsx");

        return OperationResult.Success(new ExportFileResult(bytes, ExcelContentType, fileName));
    }

    private async Task<(StudioProfileDto? Studio, StoredLogoContent? Logo)> LoadStudioAndLogoAsync(
        Guid? projectTenantId,
        CancellationToken cancellationToken)
    {
        if (projectTenantId.HasValue)
        {
            var resolved = await studioProfileService
                .GetProfileAndLogoForTenantAsync(projectTenantId.Value, cancellationToken)
                .ConfigureAwait(false);
            if (resolved.Studio is not null)
            {
                return resolved;
            }
        }

        var profileResult = await studioProfileService.GetProfileAsync(cancellationToken).ConfigureAwait(false);
        if (!profileResult.IsSuccess || profileResult.Value is null)
        {
            return (null, null);
        }

        StoredLogoContent? logo = null;
        if (profileResult.Value.HasLogo)
        {
            var logoResult = await studioProfileService.GetLogoAsync(cancellationToken).ConfigureAwait(false);
            if (logoResult.IsSuccess && logoResult.Value is not null)
            {
                logo = logoResult.Value;
            }
        }

        return (profileResult.Value, logo);
    }

    private async Task<OperationResult<ProfessionalDataset>> LoadProfessionalDatasetAsync(
        Guid projectId,
        Guid versionId,
        string? indexType,
        string? basePeriod,
        CancellationToken cancellationToken)
    {
        var project = await projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken)
            .ConfigureAwait(false);
        if (project is null)
        {
            return OperationResult.Failure<ProfessionalDataset>(
                OperationErrorKind.NotFound,
                "Proyecto no encontrado.");
        }

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<ProfessionalDataset>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        var projectDetail = ProjectService.MapProjectDetail(project, version);

        var profResult = FinancialsService.GetProfessionalSummaryFromVersion(version, null);
        if (!profResult.IsSuccess || profResult.Value is null)
        {
            return OperationResult.Failure<ProfessionalDataset>(
                profResult.ErrorKind,
                profResult.ErrorMessage ?? "No se pudo calcular el presupuesto profesional.");
        }

        var explosionResult = ResourceExplosionService.GetResourceExplosionFromVersion(version, null);
        if (!explosionResult.IsSuccess || explosionResult.Value is null)
        {
            return OperationResult.Failure<ProfessionalDataset>(
                explosionResult.ErrorKind,
                explosionResult.ErrorMessage ?? "No se pudo calcular la explosión de insumos.");
        }

        var varianceResult = await actualExecutionService
            .GetVarianceReportFromVersionAsync(version, cancellationToken)
            .ConfigureAwait(false);
        if (!varianceResult.IsSuccess || varianceResult.Value is null)
        {
            return OperationResult.Failure<ProfessionalDataset>(
                varianceResult.ErrorKind,
                varianceResult.ErrorMessage ?? "No se pudo calcular el control de desviaciones.");
        }

        var curveResult = await planningService
            .GetInvestmentCurveFromVersionAsync(version, "BASE", indexType ?? "NONE", basePeriod, cancellationToken)
            .ConfigureAwait(false);
        if (!curveResult.IsSuccess || curveResult.Value is null)
        {
            return OperationResult.Failure<ProfessionalDataset>(
                curveResult.ErrorKind,
                curveResult.ErrorMessage ?? "No se pudo calcular la curva de inversión.");
        }

        var ganttResult = await planningService
            .GetGanttFromVersionAsync(version, cancellationToken)
            .ConfigureAwait(false);

        var (studio, logo) = await LoadStudioAndLogoAsync(project.TenantId, cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(new ProfessionalDataset(
            studio,
            logo,
            projectDetail,
            profResult.Value,
            explosionResult.Value,
            varianceResult.Value,
            curveResult.Value,
            ganttResult.IsSuccess ? ganttResult.Value : null));
    }

    private static string SanitizeFileName(string raw)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(raw.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        return cleaned.Replace(' ', '_');
    }

    private sealed record ProfessionalDataset(
        StudioProfileDto? Studio,
        StoredLogoContent? Logo,
        ProjectDetailDto Project,
        ProfessionalBudgetSummaryDto ProfessionalBudget,
        ResourceExplosionDto Explosion,
        ProjectVarianceReportDto VarianceReport,
        InvestmentCurveDto InvestmentCurve,
        GanttChartDto? Gantt);
}

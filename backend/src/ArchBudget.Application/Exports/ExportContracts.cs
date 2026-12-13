using ArchBudget.Application.Certificates;
using ArchBudget.Application.Execution;
using ArchBudget.Application.Financials;
using ArchBudget.Application.Planning;
using ArchBudget.Application.Procurement;
using ArchBudget.Application.Projects;

namespace ArchBudget.Application.Exports;

public sealed record ExportFileResult(
    byte[] Content,
    string ContentType,
    string FileName);

public sealed record ClientPdfExportPayload(
    StudioProfileDto? Studio,
    StoredLogoContent? StudioLogo,
    ProjectDetailDto Project,
    ClientBudgetSummaryDto ClientBudget,
    DateTimeOffset GeneratedAtUtc);

public sealed record ProfessionalPdfExportPayload(
    StudioProfileDto? Studio,
    StoredLogoContent? StudioLogo,
    ProjectDetailDto Project,
    ProfessionalBudgetSummaryDto ProfessionalBudget,
    ResourceExplosionDto Explosion,
    ProjectVarianceReportDto VarianceReport,
    InvestmentCurveDto InvestmentCurve,
    DateTimeOffset GeneratedAtUtc,
    GanttChartDto? Gantt = null);

public sealed record TriplicateCertificatePdfPayload(
    StudioProfileDto? Studio,
    StoredLogoContent? StudioLogo,
    CertificateTriplicatePayloadDto Triplicate,
    DateTimeOffset GeneratedAtUtc);

public sealed record ProfessionalExcelExportPayload(
    StudioProfileDto? Studio,
    ProjectDetailDto Project,
    ProfessionalBudgetSummaryDto ProfessionalBudget,
    ResourceExplosionDto Explosion,
    ProjectVarianceReportDto VarianceReport,
    InvestmentCurveDto InvestmentCurve,
    DateTimeOffset GeneratedAtUtc,
    GanttChartDto? Gantt = null);

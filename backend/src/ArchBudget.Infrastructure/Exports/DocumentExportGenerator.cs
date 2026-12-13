using ArchBudget.Application.Exports;

namespace ArchBudget.Infrastructure.Exports;

internal sealed class DocumentExportGenerator : IDocumentExportGenerator
{
    public byte[] GenerateClientBudgetPdf(ClientPdfExportPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return ClientBudgetPdfBuilder.Build(payload);
    }

    public byte[] GenerateProfessionalBudgetPdf(ProfessionalPdfExportPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return ProfessionalBudgetPdfBuilder.Build(payload);
    }

    public byte[] GenerateTriplicateCertificatePdf(TriplicateCertificatePdfPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return TriplicateCertificatePdfBuilder.Build(payload);
    }

    public byte[] GenerateProfessionalExcel(ProfessionalExcelExportPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return ProfessionalExcelBuilder.Build(payload);
    }
}

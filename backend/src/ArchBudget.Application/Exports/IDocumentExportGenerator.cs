namespace ArchBudget.Application.Exports;

public interface IDocumentExportGenerator
{
    byte[] GenerateClientBudgetPdf(ClientPdfExportPayload payload);
    byte[] GenerateProfessionalBudgetPdf(ProfessionalPdfExportPayload payload);
    byte[] GenerateTriplicateCertificatePdf(TriplicateCertificatePdfPayload payload);
    byte[] GenerateProfessionalExcel(ProfessionalExcelExportPayload payload);
}

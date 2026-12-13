using ArchBudget.Application.Exports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ArchBudget.Infrastructure.Exports;

internal static class TriplicateCertificatePdfBuilder
{
    public static byte[] Build(TriplicateCertificatePdfPayload payload)
    {
        PdfDocumentTheme.EnsureInitialized();

        var tri = payload.Triplicate;
        var cert = tri.Certificate;
        var baseCcy = cert.BaseCurrencyCode;
        var secCcy = cert.SecondaryCurrencyCode;

        var document = Document.Create(container =>
        {
            foreach (var copy in tri.Copies)
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(24);
                    page.PageColor(PdfDocumentTheme.White);
                    page.DefaultTextStyle(x => x
                        .FontFamily(PdfDocumentTheme.SansFont)
                        .FontSize(8)
                        .FontColor(PdfDocumentTheme.InkPrimary)
                        .DisableFontFeature("liga"));

                    page.Header().Element(h => PdfDocumentTheme.ComposeHeader(
                        h,
                        payload.Studio,
                        payload.StudioLogo,
                        $"Certificado de Obra N° {cert.CertificateNumber} — {copy.CopyLabel}",
                        tri.ProjectCode,
                        cert.CertificateNumber,
                        payload.GeneratedAtUtc,
                        rightStampText: copy.CopyLabel,
                        rightStampSubtext: copy.RecipientLabel));

                    page.Content().PaddingVertical(8).Column(col =>
                    {
                        col.Spacing(8);

                        // Project & Period metadata box
                        col.Item().Border(1).BorderColor(PdfDocumentTheme.InkPrimary).Column(meta =>
                        {
                            meta.Item().Background(PdfDocumentTheme.Surface).BorderBottom(0.5f)
                                .BorderColor(PdfDocumentTheme.BorderStrong).Padding(5).Row(r =>
                                {
                                    r.RelativeItem().Column(c =>
                                    {
                                        c.Item().Text($"OBRA: {tri.ProjectCode} — {tri.ProjectName}").Bold();
                                        c.Item().Text($"Ubicación: {tri.ProjectLocation}").FontSize(7.5f);
                                        c.Item().Text($"Comitente: {tri.ClientName} {(string.IsNullOrWhiteSpace(tri.ClientTaxId) ? string.Empty : $"({tri.ClientTaxId})")}").FontSize(7.5f);
                                    });
                                    r.ConstantItem(200).AlignRight().Column(c =>
                                    {
                                        c.Item().AlignRight().Text($"CERTIFICADO: {cert.CertificateNumber} ({cert.Status})")
                                            .FontFamily(PdfDocumentTheme.MonoFont).Bold();
                                        c.Item().AlignRight().Text($"Período: {cert.PeriodStart:yyyy-MM-dd} al {cert.PeriodEnd:yyyy-MM-dd}")
                                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                        c.Item().AlignRight().Text($"Fecha emisión: {cert.IssueDate:yyyy-MM-dd} · Ejemplar {copy.CopyNumber}/3")
                                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                    });
                                });

                            meta.Item().Padding(5).Row(r =>
                            {
                                r.RelativeItem().Text(
                                        $"TC ({cert.AppliedExchangeRateType}): {PdfDocumentTheme.FormatRate(cert.AppliedExchangeRateValue)} {baseCcy}/{secCcy} ({cert.AppliedExchangeRateDate:yyyy-MM-dd})")
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                r.RelativeItem().AlignRight().Text(
                                        !string.IsNullOrWhiteSpace(cert.IndexType)
                                            ? $"Redeterminación {cert.IndexType} ({cert.BaseIndexPeriodCode} → {cert.CertIndexPeriodCode}): Factor {PdfDocumentTheme.FormatFactor(cert.IndexAdjustmentFactor)}"
                                            : "Sin ajuste por índice IPC/ICC (Factor 1,000000)")
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                            });
                        });

                        // Certified Items Table
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.ConstantColumn(52);
                                cols.RelativeColumn(3);
                                cols.ConstantColumn(26);
                                cols.ConstantColumn(44);
                                cols.ConstantColumn(44);
                                cols.ConstantColumn(44);
                                cols.ConstantColumn(46);
                                cols.ConstantColumn(40);
                                cols.ConstantColumn(68);
                                cols.ConstantColumn(68);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("CÓD.").FontSize(6.8f).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("ÍTEM CERTIFICADO").FontSize(6.8f).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignCenter().Text("UN.").FontSize(6.8f).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("CONTR.").FontSize(6.8f).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("ANT.").FontSize(6.8f).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("PERÍODO").FontSize(6.8f).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("ACUM.").FontSize(6.8f).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("AV.%").FontSize(6.8f).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("IMP. PER.").FontSize(6.8f).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("IMP. ACUM.").FontSize(6.8f).Bold();
                            });

                            foreach (var line in cert.Lines)
                            {
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                    .Text(line.ItemCode).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).Text(line.ItemName).FontSize(7);
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignCenter()
                                    .Text(line.Unit).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(line.ContractQuantity)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(line.PreviousCertifiedQuantity)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(line.CurrentPeriodQuantity)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f).Bold();
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(line.AccumulatedQuantity)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text($"{DocumentLabels.FormatDecimalAr(line.AccumulatedPercentage, 1)}%").FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(line.CurrentPeriodAmount)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(line.AccumulatedAmount)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                            }
                        });

                        // Financial Liquidation Summary
                        col.Item().Table(fin =>
                        {
                            fin.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(4);
                                cols.ConstantColumn(120);
                            });

                            void AddRow(string label, decimal amount, bool subtotal = false)
                            {
                                Func<IContainer, IContainer> style = subtotal
                                    ? PdfDocumentTheme.TableSubtotalCell
                                    : PdfDocumentTheme.TableBodyCell;
                                fin.Cell().Element(style).Text(label).FontSize(8);
                                fin.Cell().Element(style).AlignRight()
                                    .Text(PdfDocumentTheme.FormatMoney(amount, baseCcy))
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                            }

                            AddRow("Subtotal Directo del Período", cert.DirectCurrentPeriodAmount);
                            if (cert.ProportionalIndirectsAmount != 0m)
                            {
                                AddRow("Costos Indirectos Proporcionales", cert.ProportionalIndirectsAmount);
                            }
                            if (cert.ProportionalFeesAmount != 0m)
                            {
                                AddRow("Honorarios y Aportes Proporcionales", cert.ProportionalFeesAmount);
                            }
                            if (cert.IndexAdjustmentAmount != 0m)
                            {
                                AddRow($"Ajuste por Índice {cert.IndexType} (Factor {PdfDocumentTheme.FormatFactor(cert.IndexAdjustmentFactor)})", cert.IndexAdjustmentAmount);
                            }
                            AddRow("Importe Bruto del Período", cert.GrossCurrentPeriodAmount, subtotal: true);
                            if (cert.RetentionFundAmount != 0m)
                            {
                                AddRow($"(-) Fondo de Reparo ({PdfDocumentTheme.FormatPercent(cert.RetentionFundPercent)})", -cert.RetentionFundAmount);
                            }
                            if (cert.AdvanceDeductionAmount != 0m)
                            {
                                AddRow($"(-) Deducción de Anticipo Financiero ({PdfDocumentTheme.FormatPercent(cert.AdvanceDeductionPercent)})", -cert.AdvanceDeductionAmount);
                            }

                            fin.Cell().Element(PdfDocumentTheme.TableTotalCell)
                                .Text($"IMPORTE NETO A CERTIFICAR ({copy.CopyLabel}) · Ref. {PdfDocumentTheme.FormatMoney(cert.NetPayableSecondary, secCcy)}")
                                .FontSize(8.5f).Bold().FontColor(PdfDocumentTheme.White);
                            fin.Cell().Element(PdfDocumentTheme.TableTotalCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(cert.NetPayablePrimary, baseCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(9).Bold().FontColor(PdfDocumentTheme.White);
                        });

                        if (!string.IsNullOrWhiteSpace(cert.Notes))
                        {
                            col.Item().Border(0.5f).BorderColor(PdfDocumentTheme.BorderLight).Padding(4)
                                .Text($"Observaciones: {cert.Notes}").FontSize(7.5f);
                        }

                        // 3 Formal Signature Blocks
                        col.Item().PaddingTop(18).Row(sigs =>
                        {
                            sigs.Spacing(14);
                            foreach (var block in copy.SignatureBlocks)
                            {
                                sigs.RelativeItem().Border(0.5f).BorderColor(PdfDocumentTheme.BorderStrong)
                                    .Padding(8).Column(sb =>
                                    {
                                        sb.Item().Text(block.RoleTitle.ToUpperInvariant())
                                            .FontSize(7).Bold().FontColor(PdfDocumentTheme.InkSecondary);
                                        sb.Item().PaddingTop(28).BorderBottom(0.75f).BorderColor(PdfDocumentTheme.InkPrimary);
                                        sb.Item().PaddingTop(3).Text(block.CounterpartyName).FontSize(7.5f).Bold();
                                        sb.Item().Text(block.ClarificationLine)
                                            .FontSize(6.8f).FontColor(PdfDocumentTheme.InkSecondary);
                                    });
                            }
                        });
                    });

                    page.Footer().Element(f => PdfDocumentTheme.ComposeFooter(
                        f, payload.Studio, $"{cert.CertificateNumber} · {copy.CopyLabel}", payload.GeneratedAtUtc, PdfDocumentKind.WorkCertificate));
                });
            }
        });

        return document.GeneratePdf();
    }
}

using ArchBudget.Application.Exports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace ArchBudget.Infrastructure.Exports;

internal static class ClientBudgetPdfBuilder
{
    public static byte[] Build(ClientPdfExportPayload payload)
    {
        PdfDocumentTheme.EnsureInitialized();

        var project = payload.Project;
        var client = payload.ClientBudget;
        var baseCcy = client.BaseCurrencyCode;
        var secCcy = client.SecondaryCurrencyCode;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.PageColor(PdfDocumentTheme.White);
                page.DefaultTextStyle(x => x
                    .FontFamily(PdfDocumentTheme.SansFont)
                    .FontSize(8.5f)
                    .FontColor(PdfDocumentTheme.InkPrimary)
                    .DisableFontFeature("liga"));

                page.Header().Element(h => PdfDocumentTheme.ComposeHeader(
                    h,
                    payload.Studio,
                    payload.StudioLogo,
                    "Presupuesto de Obra — Oferta Comercial",
                    project.Code,
                    client.VersionCode,
                    payload.GeneratedAtUtc));

                page.Content().PaddingVertical(8).Column(col =>
                {
                    col.Spacing(8);

                    // 1. Commercial cover & client data grid
                    col.Item().Border(1).BorderColor(PdfDocumentTheme.InkPrimary).Column(info =>
                    {
                        info.Item().Background(PdfDocumentTheme.Surface).BorderBottom(0.5f)
                            .BorderColor(PdfDocumentTheme.BorderStrong).Padding(5).Row(r =>
                            {
                                r.RelativeItem().Column(c =>
                                {
                                    c.Item().Text("OBRA / PROYECTO").FontSize(7).Bold()
                                        .FontColor(PdfDocumentTheme.InkSecondary);
                                    c.Item().Text($"{project.Code} — {project.Name}").FontSize(10).Bold();
                                    c.Item().Text($"Ubicación: {project.Location}").FontSize(8);
                                    c.Item().Text(
                                            $"Superficie Cubierta: {PdfDocumentTheme.FormatQty(project.CoveredAreaM2)} m²  |  Semicubierta: {PdfDocumentTheme.FormatQty(project.SemiCoveredAreaM2)} m²")
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                });

                                r.RelativeItem().BorderLeft(0.5f).BorderColor(PdfDocumentTheme.BorderLight)
                                    .PaddingLeft(8).Column(c =>
                                    {
                                        c.Item().Text("COMITENTE").FontSize(7).Bold()
                                            .FontColor(PdfDocumentTheme.InkSecondary);
                                        c.Item().Text(project.ClientName).FontSize(9.5f).Bold();
                                        if (!string.IsNullOrWhiteSpace(project.ClientTaxId))
                                        {
                                            c.Item().Text($"ID Fiscal / CUIT: {project.ClientTaxId}")
                                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                        }
                                        if (!string.IsNullOrWhiteSpace(project.ClientAddress))
                                        {
                                            c.Item().Text($"Domicilio: {project.ClientAddress}").FontSize(7.5f);
                                        }
                                        if (!string.IsNullOrWhiteSpace(project.ClientContact))
                                        {
                                            c.Item().Text($"Contacto: {project.ClientContact}").FontSize(7.5f);
                                        }
                                    });
                            });

                        info.Item().Padding(5).Row(r =>
                        {
                            r.RelativeItem().Text($"Plazo estimado: {project.ExecutionTermDays} días")
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                            r.RelativeItem().Text($"Validez de oferta: {project.OfferValidityDays} días")
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                            r.RelativeItem().AlignRight().Text(
                                    $"TC Ref. ({client.AppliedExchangeRateType}): 1 {secCcy} = {PdfDocumentTheme.FormatRate(client.AppliedExchangeRateValue)} {baseCcy} ({client.AppliedExchangeRateDate:yyyy-MM-dd})")
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                        });
                    });

                    // 2. Hierarchical Budget Table (NO APUs, NO internal indirect breakdown)
                    col.Item().Element(c => PdfDocumentTheme.ComposeSectionTitle(
                        c, "SEC-01", "Presupuesto Detallado por Rubros, Subrubros e Ítems"));

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(62);  // Código
                            cols.RelativeColumn(4);   // Descripción
                            cols.ConstantColumn(34);  // Unid.
                            cols.ConstantColumn(52);  // Cantidad
                            cols.ConstantColumn(78);  // P. Unitario
                            cols.ConstantColumn(86);  // Subtotal
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("CÓDIGO").FontSize(7.5f).Bold();
                            header.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("DESCRIPCIÓN DE TAREAS").FontSize(7.5f).Bold();
                            header.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignCenter().Text("UNID.").FontSize(7.5f).Bold();
                            header.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("CANT.").FontSize(7.5f).Bold();
                            header.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text($"P. UNIT. ({baseCcy})").FontSize(7.5f).Bold();
                            header.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text($"SUBTOTAL ({baseCcy})").FontSize(7.5f).Bold();
                        });

                        foreach (var chapter in client.Chapters)
                        {
                            table.Cell().Element(PdfDocumentTheme.TableSubtotalCell)
                                .Text(chapter.Code).FontFamily(PdfDocumentTheme.MonoFont).FontSize(8).Bold();
                            table.Cell().ColumnSpan(4).Element(PdfDocumentTheme.TableSubtotalCell)
                                .Text(chapter.Name.ToUpperInvariant()).FontSize(8).Bold();
                            table.Cell().Element(PdfDocumentTheme.TableSubtotalCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(chapter.SubtotalPrimary, baseCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8).Bold();

                            foreach (var sub in chapter.SubChapters)
                            {
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                    .Text(sub.Code).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).SemiBold();
                                table.Cell().ColumnSpan(4).Element(PdfDocumentTheme.TableBodyCell)
                                    .Text(sub.Name).FontSize(7.5f).SemiBold();
                                table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatMoney(sub.SubtotalPrimary, baseCcy))
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).SemiBold();

                                foreach (var item in sub.Items)
                                {
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                        .Text(item.Code).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).Column(desc =>
                                    {
                                        desc.Item().Text(item.Name).FontSize(8);
                                        if (!string.IsNullOrWhiteSpace(item.TechnicalDescription))
                                        {
                                            desc.Item().Text(item.TechnicalDescription)
                                                .FontSize(7).FontColor(PdfDocumentTheme.InkSecondary);
                                        }
                                    });
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignCenter()
                                        .Text(item.Unit).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatQty(item.TakeoffQuantity))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatMoney(item.UnitPricePrimary, baseCcy))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatMoney(item.SubtotalPrimary, baseCcy))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                }
                            }
                        }
                    });

                    // 3. Shielded Consolidated Financial Summary (ONLY single Global Indirect Item + optional Fees)
                    col.Item().Element(c => PdfDocumentTheme.ComposeSectionTitle(
                        c, "SEC-02", "Resumen Económico Consolidado"));

                    col.Item().Table(summary =>
                    {
                        summary.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(70);
                            cols.RelativeColumn(4);
                            cols.ConstantColumn(105);
                            cols.ConstantColumn(95);
                        });

                        summary.Header(h =>
                        {
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("CÓDIGO").FontSize(7.5f).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("CONCEPTO").FontSize(7.5f).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text($"IMPORTE ({baseCcy})").FontSize(7.5f).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text($"REF. ({secCcy})").FontSize(7.5f).Bold();
                        });

                        // Direct Work Subtotal
                        summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                            .Text("OBRA-DIR").FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                        summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                            .Text("Subtotal Ejecución de Obra (Ítems presupuestados)").FontSize(8);
                        summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(client.DirectWorkTotalPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                        summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(client.DirectWorkTotalSecondary, secCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);

                        // Single Consolidated Global Indirect Cost Item (STRICT SHIELDING)
                        var globalInd = client.GlobalIndirectCostItem;
                        summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                            .Text(globalInd.Code).FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                        summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                            .Text(globalInd.Label).FontSize(8);
                        summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(globalInd.AmountPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                        summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(globalInd.AmountSecondary, secCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);

                        // Work Subtotal
                        summary.Cell().Element(PdfDocumentTheme.TableSubtotalCell)
                            .Text("SUB-OBRA").FontFamily(PdfDocumentTheme.MonoFont).FontSize(8).Bold();
                        summary.Cell().Element(PdfDocumentTheme.TableSubtotalCell)
                            .Text("Subtotal General de Obra").FontSize(8).Bold();
                        summary.Cell().Element(PdfDocumentTheme.TableSubtotalCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(client.WorkSubtotalPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8).Bold();
                        summary.Cell().Element(PdfDocumentTheme.TableSubtotalCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(client.WorkSubtotalSecondary, secCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8).Bold();

                        // Fees & Contributions (only if enabled in client view)
                        if (client.FeesAndContributions is not null)
                        {
                            var fees = client.FeesAndContributions;
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text("HON-PROF").FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text("Honorarios Profesionales").FontSize(8);
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(fees.ProfessionalFeesPrimary, baseCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(fees.ProfessionalFeesSecondary, secCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);

                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text("AP-PREV").FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text("Aportes Previsionales").FontSize(8);
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(fees.PensionContributionPrimary, baseCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(fees.PensionContributionSecondary, secCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);

                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text("AP-COL").FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text("Aportes Colegiales").FontSize(8);
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(fees.CollegeContributionPrimary, baseCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                            summary.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(fees.CollegeContributionSecondary, secCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8);
                        }

                        // Grand Total
                        summary.Cell().Element(PdfDocumentTheme.TableTotalCell)
                            .Text("TOTAL").FontFamily(PdfDocumentTheme.MonoFont).FontSize(9).Bold().FontColor(PdfDocumentTheme.White);
                        summary.Cell().Element(PdfDocumentTheme.TableTotalCell)
                            .Text("TOTAL GENERAL PRESUPUESTADO").FontSize(9).Bold().FontColor(PdfDocumentTheme.White);
                        summary.Cell().Element(PdfDocumentTheme.TableTotalCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(client.ClientGrandTotalPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(9).Bold().FontColor(PdfDocumentTheme.White);
                        summary.Cell().Element(PdfDocumentTheme.TableTotalCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(client.ClientGrandTotalSecondary, secCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(9).Bold().FontColor(PdfDocumentTheme.White);
                    });

                    // 4. Commercial Terms, Exclusions & Technical Clarifications
                    col.Item().Element(c => PdfDocumentTheme.ComposeSectionTitle(
                        c, "SEC-03", "Condiciones Comerciales, Exclusiones y Aclaraciones"));

                    col.Item().Border(0.5f).BorderColor(PdfDocumentTheme.BorderStrong).Padding(6).Column(terms =>
                    {
                        terms.Spacing(4);
                        var payTerms = !string.IsNullOrWhiteSpace(project.PaymentTerms)
                            ? project.PaymentTerms
                            : payload.Studio?.DefaultPaymentTerms ?? "Según certificación mensual de avance.";
                        var exclusions = !string.IsNullOrWhiteSpace(project.Exclusions)
                            ? project.Exclusions
                            : payload.Studio?.DefaultExclusions ?? "No incluye derechos municipales ni tareas no listadas.";

                        terms.Item().Text($"Condiciones de pago: {payTerms}").FontSize(8);
                        terms.Item().Text($"Exclusiones: {exclusions}").FontSize(8);
                        if (!string.IsNullOrWhiteSpace(project.TechnicalNotes))
                        {
                            terms.Item().Text($"Aclaraciones técnicas: {project.TechnicalNotes}").FontSize(8);
                        }
                    });
                });

                page.Footer().Element(f => PdfDocumentTheme.ComposeFooter(
                    f, payload.Studio, client.VersionCode, payload.GeneratedAtUtc, PdfDocumentKind.ClientBudget));
            });
        });

        return document.GeneratePdf();
    }
}

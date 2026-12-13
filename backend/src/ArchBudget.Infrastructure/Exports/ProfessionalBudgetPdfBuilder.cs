using ArchBudget.Application.Exports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace ArchBudget.Infrastructure.Exports;

internal static class ProfessionalBudgetPdfBuilder
{
    public static byte[] Build(ProfessionalPdfExportPayload payload)
    {
        PdfDocumentTheme.EnsureInitialized();

        var project = payload.Project;
        var prof = payload.ProfessionalBudget;
        var tree = prof.DirectBudget;
        var baseCcy = tree.BaseCurrencyCode;
        var secCcy = tree.SecondaryCurrencyCode;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(22);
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
                    "Legajo Técnico Profesional — Presupuesto, APU, Insumos y Control",
                    project.Code,
                    tree.VersionCode,
                    payload.GeneratedAtUtc));

                page.Content().PaddingVertical(6).Column(col =>
                {
                    col.Spacing(8);

                    // Meta summary strip
                    col.Item().Border(1).BorderColor(PdfDocumentTheme.InkPrimary).Background(PdfDocumentTheme.Surface)
                        .Padding(5).Row(r =>
                        {
                            r.RelativeItem().Text($"Obra: {project.Code} — {project.Name} ({project.Location})").Bold();
                            r.ConstantItem(210).AlignRight().Text(
                                    $"TC {tree.AppliedExchangeRateType}: {PdfDocumentTheme.FormatRate(tree.AppliedExchangeRateValue)} {baseCcy}/{secCcy} ({tree.AppliedExchangeRateDate:yyyy-MM-dd})")
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                        });

                    // =====================================================
                    // ANEXO 1: PRESUPUESTO COMPLETO DISCRIMINADO
                    // =====================================================
                    col.Item().Element(c => PdfDocumentTheme.ComposeSectionTitle(
                        c, "ANX-01", "Presupuesto Técnico Directo (Materiales / Mano de Obra / Incidencia)"));

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(50);
                            cols.RelativeColumn(3.0f);
                            cols.ConstantColumn(26);
                            cols.ConstantColumn(40);
                            cols.ConstantColumn(56);
                            cols.ConstantColumn(56);
                            cols.ConstantColumn(58);
                            cols.ConstantColumn(92);
                            cols.ConstantColumn(46);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("CÓD.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("DESCRIPCIÓN").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignCenter().Text("UN.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("CANT.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("MAT. U.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("MO U.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("UNIT. DIR.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text($"SUBT. ({baseCcy})").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("INC. %").FontSize(7).Bold();
                        });

                        foreach (var ch in tree.Chapters)
                        {
                            table.Cell().Element(PdfDocumentTheme.TableSubtotalCell)
                                .Text(ch.Code).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).Bold();
                            table.Cell().ColumnSpan(6).Element(PdfDocumentTheme.TableSubtotalCell)
                                .Text(ch.Name.ToUpperInvariant()).FontSize(7.5f).Bold();
                            table.Cell().Element(PdfDocumentTheme.TableSubtotalCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatQty(ch.ChapterDirectTotal))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).Bold();
                            table.Cell().Element(PdfDocumentTheme.TableSubtotalCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatPercent(ch.IncidencePercent))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7).Bold();

                            foreach (var sub in ch.SubChapters)
                            {
                                foreach (var item in sub.Items)
                                {
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                        .Text(item.Code).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                        .Text(item.Name).FontSize(7.5f);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignCenter()
                                        .Text(item.Unit).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatQty(item.TakeoffQuantity))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatQty(item.MaterialsUnitCost))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatQty(item.LaborUnitCost))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatQty(item.ItemDirectUnitCost))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatQty(item.ItemDirectTotal))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                    table.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatPercent(item.IncidencePercent))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                }
                            }
                        }

                        table.Cell().ColumnSpan(7).Element(PdfDocumentTheme.TableTotalCell)
                            .Text("TOTAL COSTO DIRECTO DE OBRA").FontSize(8).Bold().FontColor(PdfDocumentTheme.White);
                        table.Cell().Element(PdfDocumentTheme.TableTotalCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.DirectTotalPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(8).Bold().FontColor(PdfDocumentTheme.White);
                        table.Cell().Element(PdfDocumentTheme.TableTotalCell).AlignRight()
                            .Text("100,00 %").FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).Bold().FontColor(PdfDocumentTheme.White);
                    });

                    // =====================================================
                    // ANEXO 2: DESGLOSE APU POR ÍTEM
                    // =====================================================
                    col.Item().PageBreak();
                    col.Item().Element(c => PdfDocumentTheme.ComposeSectionTitle(
                        c, "ANX-02", "Análisis de Precios Unitarios (APU) por Ítem"));

                    var allItems = tree.Chapters
                        .SelectMany(c => c.SubChapters)
                        .SelectMany(s => s.Items)
                        .ToList();

                    foreach (var item in allItems)
                    {
                        col.Item().Border(0.5f).BorderColor(PdfDocumentTheme.BorderStrong).Column(box =>
                        {
                            box.Item().Background(PdfDocumentTheme.Surface).Padding(4).Row(r =>
                            {
                                r.RelativeItem().Text($"{item.Code} — {item.Name} ({item.Unit})").Bold().FontSize(8);
                                r.ConstantItem(170).AlignRight()
                                    .Text($"Unitario Directo: {PdfDocumentTheme.FormatMoney(item.ItemDirectUnitCost, baseCcy)}")
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).Bold();
                            });

                            box.Item().Table(apu =>
                            {
                                apu.ColumnsDefinition(cols =>
                                {
                                    cols.ConstantColumn(54);
                                    cols.ConstantColumn(58);
                                    cols.RelativeColumn(3);
                                    cols.ConstantColumn(26);
                                    cols.ConstantColumn(44);
                                    cols.ConstantColumn(38);
                                    cols.ConstantColumn(48);
                                    cols.ConstantColumn(62);
                                    cols.ConstantColumn(70);
                                });

                                apu.Header(h =>
                                {
                                    h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("INSUMO").FontSize(6.8f).Bold();
                                    h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("TIPO").FontSize(6.8f).Bold();
                                    h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("DESCRIPCIÓN").FontSize(6.8f).Bold();
                                    h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignCenter().Text("UN.").FontSize(6.8f).Bold();
                                    h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("CONS.").FontSize(6.8f).Bold();
                                    h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("DESP.%").FontSize(6.8f).Bold();
                                    h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("CANT.EF.").FontSize(6.8f).Bold();
                                    h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("P.UNIT.").FontSize(6.8f).Bold();
                                    h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("COSTO").FontSize(6.8f).Bold();
                                });

                                foreach (var line in item.Lines)
                                {
                                    apu.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                        .Text(line.ResourceCode).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                    apu.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                        .Text(DocumentLabels.ResourceTypeLabel(line.ResourceType)).FontSize(6.8f);
                                    apu.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                        .Text(line.ResourceName).FontSize(7);
                                    apu.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignCenter()
                                        .Text(line.Unit).FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                    apu.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatRate(line.ConsumptionPerUnit))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                    apu.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatQty(line.TheoreticalWastePercent))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                    apu.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatRate(line.EffectiveQuantity))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                    apu.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatQty(line.UnitPriceInBaseCurrency))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                    apu.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                        .Text(PdfDocumentTheme.FormatQty(line.LineDirectCost))
                                        .FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                                }
                            });
                        });
                    }

                    // =====================================================
                    // ANEXO 3: COSTOS INDIRECTOS, HONORARIOS Y APORTES
                    // =====================================================
                    col.Item().PageBreak();
                    col.Item().Element(c => PdfDocumentTheme.ComposeSectionTitle(
                        c, "ANX-03", "Desglose Interno de Costos Indirectos, Honorarios y Aportes"));

                    col.Item().Table(indTable =>
                    {
                        indTable.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(44);
                            cols.ConstantColumn(74);
                            cols.RelativeColumn(2.5f);
                            cols.ConstantColumn(68);
                            cols.ConstantColumn(42);
                            cols.ConstantColumn(94);
                            cols.ConstantColumn(72);
                        });

                        indTable.Header(h =>
                        {
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("CÓD.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("CATEGORÍA").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("DESCRIPCIÓN").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("MODO").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("VALOR").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text($"IMPORTE ({baseCcy})").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text($"REF. ({secCcy})").FontSize(7).Bold();
                        });

                        foreach (var ind in prof.IndirectCostItems)
                        {
                            indTable.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text(ind.Code).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                            indTable.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text(DocumentLabels.IndirectCategoryLabel(ind.Category)).FontSize(7);
                            indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).Text(ind.Description).FontSize(7.2f);
                            indTable.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text(DocumentLabels.CalculationModeLabel(ind.CalculationMode)).FontSize(6.8f);
                            indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatQty(ind.Value)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                            indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(ind.CalculatedAmountPrimary, baseCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                            indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatMoney(ind.CalculatedAmountSecondary, secCcy))
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                        }

                        indTable.Cell().ColumnSpan(5).Element(PdfDocumentTheme.TableSubtotalCell)
                            .Text("TOTAL COSTOS INDIRECTOS").Bold();
                        indTable.Cell().Element(PdfDocumentTheme.TableSubtotalCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.IndirectTotalPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).Bold();
                        indTable.Cell().Element(PdfDocumentTheme.TableSubtotalCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.IndirectTotalSecondary, secCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).Bold();

                        indTable.Cell().ColumnSpan(5).Element(PdfDocumentTheme.TableBodyCell)
                            .Text($"Honorarios Profesionales ({DocumentLabels.CalculationModeLabel(prof.FeeConfig.FeeMode)} · {PdfDocumentTheme.FormatQty(prof.FeeConfig.FeeValue)})");
                        indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.ProfessionalFeesPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                        indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.ProfessionalFeesSecondary, secCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);

                        indTable.Cell().ColumnSpan(5).Element(PdfDocumentTheme.TableBodyCell)
                            .Text($"Aportes Previsionales ({DocumentLabels.CalculationModeLabel(prof.FeeConfig.PensionContributionMode)} · {PdfDocumentTheme.FormatQty(prof.FeeConfig.PensionContributionValue)})");
                        indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.PensionContributionPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                        indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.PensionContributionSecondary, secCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);

                        indTable.Cell().ColumnSpan(5).Element(PdfDocumentTheme.TableBodyCell)
                            .Text($"Aportes Colegiales ({DocumentLabels.CalculationModeLabel(prof.FeeConfig.CollegeContributionMode)} · {PdfDocumentTheme.FormatQty(prof.FeeConfig.CollegeContributionValue)})");
                        indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.CollegeContributionPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                        indTable.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.CollegeContributionSecondary, secCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);

                        indTable.Cell().ColumnSpan(5).Element(PdfDocumentTheme.TableTotalCell)
                            .Text($"TOTAL GENERAL PROFESIONAL ({baseCcy} / {secCcy})").Bold().FontColor(PdfDocumentTheme.White);
                        indTable.Cell().Element(PdfDocumentTheme.TableTotalCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.GrandTotalPrimary, baseCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).Bold().FontColor(PdfDocumentTheme.White);
                        indTable.Cell().Element(PdfDocumentTheme.TableTotalCell).AlignRight()
                            .Text(PdfDocumentTheme.FormatMoney(prof.GrandTotalSecondary, secCcy))
                            .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).Bold().FontColor(PdfDocumentTheme.White);
                    });

                    // =====================================================
                    // ANEXO 4: EXPLOSIÓN CONSOLIDADA DE INSUMOS
                    // =====================================================
                    col.Item().PageBreak();
                    col.Item().Element(c => PdfDocumentTheme.ComposeSectionTitle(
                        c, "ANX-04", "Explosión Consolidada de Insumos (Ordenamiento ABC)"));

                    col.Item().Table(exp =>
                    {
                        exp.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(54);
                            cols.ConstantColumn(58);
                            cols.RelativeColumn(3);
                            cols.ConstantColumn(26);
                            cols.ConstantColumn(52);
                            cols.ConstantColumn(50);
                            cols.ConstantColumn(55);
                            cols.ConstantColumn(75);
                            cols.ConstantColumn(42);
                        });

                        exp.Header(h =>
                        {
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("CÓD.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("TIPO").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("INSUMO").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignCenter().Text("UN.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("NETO").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("DESP.").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("BRUTO").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text($"COSTO ({baseCcy})").FontSize(7).Bold();
                            h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("ABC").FontSize(7).Bold();
                        });

                        foreach (var r in payload.Explosion.Resources)
                        {
                            exp.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text(r.ResourceCode).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                            exp.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                .Text(DocumentLabels.ResourceTypeLabel(r.ResourceType)).FontSize(7);
                            exp.Cell().Element(PdfDocumentTheme.TableBodyCell).Text(r.ResourceName).FontSize(7.5f);
                            exp.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignCenter()
                                .Text(r.Unit).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                            exp.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatQty(r.NetQuantity)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                            exp.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatQty(r.WasteQuantity)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                            exp.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatQty(r.GrossQuantity)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                            exp.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text(PdfDocumentTheme.FormatQty(r.TotalCostBase)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                            exp.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                .Text($"{r.AbcClass} {DocumentLabels.FormatDecimalAr(r.IncidencePercent, 1)}%").FontFamily(PdfDocumentTheme.MonoFont).FontSize(6.8f);
                        }
                    });

                    // =====================================================
                    // ANEXO 5: CONTROL REAL (DESVIACIONES) Y CURVA DE INVERSIÓN
                    // =====================================================
                    col.Item().PageBreak();
                    col.Item().Element(c => PdfDocumentTheme.ComposeSectionTitle(
                        c, "ANX-05", "Control Real de Desviaciones, Desperdicios y Curva de Inversión"));

                    var varRep = payload.VarianceReport;
                    col.Item().Border(0.5f).BorderColor(PdfDocumentTheme.InkPrimary).Background(PdfDocumentTheme.Surface)
                        .Padding(5).Row(r =>
                        {
                            r.RelativeItem().Text($"Presupuestado: {PdfDocumentTheme.FormatMoney(varRep.BudgetedTotalPrimary, baseCcy)}")
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                            r.RelativeItem().Text($"Abonado Real: {PdfDocumentTheme.FormatMoney(varRep.ActualPaidTotalPrimary, baseCcy)}")
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                            r.RelativeItem().Text($"Desvío: {PdfDocumentTheme.FormatMoney(varRep.EconomicVariancePrimary, baseCcy)} ({DocumentLabels.VarianceStatusLabel(varRep.VarianceStatus)})")
                                .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f).Bold();
                        });

                    if (payload.InvestmentCurve.Points.Count > 0)
                    {
                        col.Item().Table(curveTbl =>
                        {
                            curveTbl.ColumnsDefinition(cols =>
                            {
                                cols.ConstantColumn(60);
                                cols.RelativeColumn();
                                cols.RelativeColumn();
                                cols.RelativeColumn();
                                cols.RelativeColumn();
                                cols.RelativeColumn();
                            });

                            curveTbl.Header(h =>
                            {
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("PERÍODO").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("PLAN. MES").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("PLAN. ACUM.").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("CERT. ACUM.").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("ABON. ACUM.").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("DESVÍO REAL-PLAN").FontSize(7).Bold();
                            });

                            foreach (var pt in payload.InvestmentCurve.Points)
                            {
                                curveTbl.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                    .Text(pt.PeriodCode).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                curveTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(pt.PlannedMonthly)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                curveTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(pt.PlannedCumulative)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                curveTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(pt.CertifiedCumulative)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                curveTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(pt.ActualPaidCumulative)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                                curveTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text(PdfDocumentTheme.FormatQty(pt.ActualVsPlannedVariance)).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.5f);
                            }
                        });
                    }
                    else
                    {
                        col.Item().Text("No existen tareas programadas ni movimientos mensuales registrados para la Curva de Inversión.")
                            .FontSize(8).FontColor(PdfDocumentTheme.InkSecondary);
                    }

                    if (payload.Gantt is { Tasks.Count: > 0 } gantt)
                    {
                        col.Item().PaddingTop(10).Text("CRONOGRAMA CONSTRUCTIVO RESUMIDO (CPM, CUADRILLAS Y HOLGURA DE REDONDEO)")
                            .FontSize(8.5f).Bold();

                        var workweekLabel = gantt.IncludeSaturdays ? "Lun–Sáb" : "Lun–Vie";
                        col.Item().Border(0.5f).BorderColor(PdfDocumentTheme.InkPrimary).Background(PdfDocumentTheme.Surface)
                            .Padding(5).Row(r =>
                            {
                                r.RelativeItem().Text($"Calendario: {workweekLabel} ({gantt.WorkdayHours:F0}h)")
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                                r.RelativeItem().Text($"Plazo Háb.: {gantt.TotalWorkingDays} d")
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f).Bold();
                                r.RelativeItem().Text($"Holg. Redondeo: {DocumentLabels.FormatDecimalAr(gantt.TotalRoundingSlackDays, 2)} d")
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                                r.RelativeItem().Text($"Críticas: {gantt.CriticalTaskCount} · Pico: {gantt.PeakOfficials} Of / {gantt.PeakHelpers} Ay")
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7.2f);
                            });

                        var childrenByParent = gantt.Tasks
                            .Where(t => t.ParentSummaryTaskId.HasValue)
                            .GroupBy(t => t.ParentSummaryTaskId!.Value)
                            .ToDictionary(g => g.Key, g => g.ToList());

                        var summaryRows = gantt.Tasks
                            .Where(t => !t.ParentSummaryTaskId.HasValue)
                            .OrderBy(t => t.SortOrder)
                            .ThenBy(t => t.TaskCode, StringComparer.Ordinal)
                            .ToList();

                        col.Item().Table(schedTbl =>
                        {
                            schedTbl.ColumnsDefinition(cols =>
                            {
                                cols.ConstantColumn(44);
                                cols.RelativeColumn(3);
                                cols.ConstantColumn(68);
                                cols.ConstantColumn(50);
                                cols.ConstantColumn(58);
                                cols.ConstantColumn(50);
                                cols.ConstantColumn(64);
                            });

                            schedTbl.Header(h =>
                            {
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("CÓD.").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).Text("RUBRO / TAREA").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignCenter().Text("OF. / AY.").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("DUR. HÁB.").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("HOLG. RED.").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignRight().Text("HOLG. CPM").FontSize(7).Bold();
                                h.Cell().Element(PdfDocumentTheme.TableHeaderCell).AlignCenter().Text("RUTA CPM").FontSize(7).Bold();
                            });

                            foreach (var rowTask in summaryRows)
                            {
                                var hasChildren = childrenByParent.TryGetValue(rowTask.Id, out var kids) && kids.Count > 0;
                                var officials = hasChildren ? kids!.Max(k => k.AssignedOfficials) : rowTask.AssignedOfficials;
                                var helpers = hasChildren ? kids!.Max(k => k.AssignedHelpers) : rowTask.AssignedHelpers;
                                var crewText = officials == 0 && helpers == 0 ? "—" : $"{officials} Of · {helpers} Ay";
                                var durDays = rowTask.ScheduledDurationDays > 0 ? rowTask.ScheduledDurationDays : rowTask.DurationDays;

                                schedTbl.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                    .Text(rowTask.TaskCode).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                schedTbl.Cell().Element(PdfDocumentTheme.TableBodyCell)
                                    .Text(rowTask.Name).FontSize(7.2f);
                                schedTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignCenter()
                                    .Text(crewText).FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                schedTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text($"{durDays} d").FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                schedTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text($"{DocumentLabels.FormatDecimalAr(rowTask.RoundingRemainderDays, 2)} d").FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                schedTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignRight()
                                    .Text($"{rowTask.TotalFloatDays} d").FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                var routeCell = schedTbl.Cell().Element(PdfDocumentTheme.TableBodyCell).AlignCenter()
                                    .Text(rowTask.IsCritical ? "[CRÍTICA]" : "NORMAL")
                                    .FontFamily(PdfDocumentTheme.MonoFont).FontSize(7);
                                if (rowTask.IsCritical)
                                {
                                    routeCell.Bold();
                                }
                            }

                            schedTbl.Cell().ColumnSpan(3).Element(PdfDocumentTheme.TableSubtotalCell)
                                .Text("CONSOLIDADO CRONOGRAMA").Bold();
                            schedTbl.Cell().Element(PdfDocumentTheme.TableSubtotalCell).AlignRight()
                                .Text($"{gantt.TotalWorkingDays} d").FontFamily(PdfDocumentTheme.MonoFont).Bold();
                            schedTbl.Cell().Element(PdfDocumentTheme.TableSubtotalCell).AlignRight()
                                .Text($"{DocumentLabels.FormatDecimalAr(gantt.TotalRoundingSlackDays, 2)} d").FontFamily(PdfDocumentTheme.MonoFont).Bold();
                            schedTbl.Cell().ColumnSpan(2).Element(PdfDocumentTheme.TableSubtotalCell).AlignCenter()
                                .Text($"{gantt.CriticalTaskCount} CRÍTICAS").FontFamily(PdfDocumentTheme.MonoFont).Bold();
                        });
                    }
                });

                page.Footer().Element(f => PdfDocumentTheme.ComposeFooter(
                    f, payload.Studio, tree.VersionCode, payload.GeneratedAtUtc, PdfDocumentKind.ProfessionalBudget));
            });
        });

        return document.GeneratePdf();
    }
}

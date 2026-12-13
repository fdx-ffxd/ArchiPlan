using System.Globalization;
using ArchBudget.Application.Exports;
using ClosedXML.Excel;

namespace ArchBudget.Infrastructure.Exports;

internal static class ProfessionalExcelBuilder
{
    private const string MoneyFormat = "#,##0.00";
    private const string QtyFormat = "#,##0.0000";
    private const string PercentFormat = "0.00%";
    private const string RateFormat = "#,##0.000000";

    private static readonly XLColor InkPrimary = XLColor.FromHtml("#000000");
    private static readonly XLColor AccentDark = XLColor.FromHtml("#111111");
    private static readonly XLColor HeaderBg = XLColor.FromHtml("#EAEAEA");
    private static readonly XLColor SurfaceBg = XLColor.FromHtml("#F4F4F4");
    private static readonly XLColor BorderLight = XLColor.FromHtml("#CCCCCC");
    private static readonly XLColor White = XLColor.FromHtml("#FFFFFF");

    public static byte[] Build(ProfessionalExcelExportPayload payload)
    {
        using var workbook = new XLWorkbook();
        workbook.Properties.Author = "ArchiPlan";
        workbook.Properties.Title = $"ArchiPlan · {payload.Project.Code} · {payload.ProfessionalBudget.DirectBudget.VersionCode}";
        workbook.Style.Font.FontName = "Arial";
        workbook.Style.Font.FontSize = 9;
        workbook.Style.Font.FontColor = InkPrimary;

        // Create the 6 mandatory sheets in exact display order
        var wsResumen = workbook.Worksheets.Add("01_Resumen");
        var wsPresupuesto = workbook.Worksheets.Add("02_Presupuesto");
        var wsApu = workbook.Worksheets.Add("03_APU");
        var wsExplosion = workbook.Worksheets.Add("04_Explosion_Insumos");
        var wsIndirectos = workbook.Worksheets.Add("05_Indirectos_Honorarios");
        var wsControlCurva = workbook.Worksheets.Add("06_Control_y_Curva");

        // Populate in dependency order so every cross-sheet cell address is exact
        var apuRowByItem = PopulateApuSheet(wsApu, payload);
        var (chapterRows, budgetDirectTotalRow, itemRowsByItemId) = PopulateBudgetSheet(wsPresupuesto, payload, apuRowByItem);
        var indirectRefs = PopulateIndirectsSheet(wsIndirectos, payload, budgetDirectTotalRow);
        PopulateSummarySheet(wsResumen, payload, chapterRows, indirectRefs);
        PopulateExplosionSheet(wsExplosion, payload);
        PopulateControlAndCurveSheet(wsControlCurva, payload, itemRowsByItemId);

        ConfigureSheetPrintAndWidths(wsResumen, [14, 48, 22, 18, 15], [2]);
        ConfigureSheetPrintAndWidths(wsPresupuesto, [14, 13, 44, 8, 14, 18, 22, 18, 15], [3]);
        ConfigureSheetPrintAndWidths(wsApu, [15, 16, 44, 8, 14, 14, 15, 18, 18], [3]);
        ConfigureSheetPrintAndWidths(wsExplosion, [14, 16, 40, 8, 15, 15, 15, 18, 22, 18, 14, 12], [3]);
        ConfigureSheetPrintAndWidths(wsIndirectos, [14, 20, 42, 22, 18, 22], [3]);
        ConfigureSheetPrintAndWidths(wsControlCurva, [15, 32, 36, 18, 18, 18, 20, 18, 18, 18, 20], [2, 3]);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static Dictionary<Guid, int> PopulateApuSheet(
        IXLWorksheet ws,
        ProfessionalExcelExportPayload payload)
    {
        var tree = payload.ProfessionalBudget.DirectBudget;
        var baseCcy = tree.BaseCurrencyCode;
        var apuTotalRowByItem = new Dictionary<Guid, int>();

        WriteSheetBanner(ws, "03 · ANÁLISIS DE PRECIOS UNITARIOS (APU)", $"{payload.Project.Code} · {tree.VersionCode}", 9);

        var row = 4;
        var headers = new[]
        {
            "Cód. Insumo", "Tipo", "Descripción", "Unid.", "Consumo",
            "Desperdicio %", "Cant. Efectiva", $"P. Unit. ({baseCcy})", $"Costo Unit. ({baseCcy})"
        };
        WriteTableHeader(ws, row, headers);
        row++;

        var allItems = tree.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .ToList();

        foreach (var item in allItems)
        {
            ws.Cell(row, 1).Value = item.Code;
            ws.Cell(row, 2).Value = "ÍTEM";
            ws.Cell(row, 3).Value = $"{item.Name} ({item.Unit})";
            StyleSubtotalRow(ws, row, 9);
            row++;

            var firstLineRow = row;
            foreach (var line in item.Lines)
            {
                ws.Cell(row, 1).Value = line.ResourceCode;
                ws.Cell(row, 2).Value = DocumentLabels.ResourceTypeLabel(line.ResourceType);
                ws.Cell(row, 3).Value = line.ResourceName;
                ws.Cell(row, 4).Value = line.Unit;
                ws.Cell(row, 5).Value = line.ConsumptionPerUnit;
                ws.Cell(row, 5).Style.NumberFormat.Format = QtyFormat;
                ws.Cell(row, 6).Value = line.TheoreticalWastePercent / 100m;
                ws.Cell(row, 6).Style.NumberFormat.Format = PercentFormat;
                ws.Cell(row, 7).FormulaA1 = $"=E{row}*(1+F{row})";
                ws.Cell(row, 7).Style.NumberFormat.Format = QtyFormat;
                ws.Cell(row, 8).Value = line.UnitPriceInBaseCurrency;
                ws.Cell(row, 8).Style.NumberFormat.Format = MoneyFormat;
                ws.Cell(row, 9).FormulaA1 = $"=ROUND(G{row}*H{row},2)";
                ws.Cell(row, 9).Style.NumberFormat.Format = MoneyFormat;
                StyleDataRow(ws, row, 9);
                row++;
            }

            var lastLineRow = row - 1;
            ws.Cell(row, 1).Value = item.Code;
            ws.Cell(row, 3).Value = $"TOTAL COSTO DIRECTO UNITARIO — {item.Code}";
            ws.Cell(row, 9).FormulaA1 = lastLineRow >= firstLineRow
                ? $"=SUM(I{firstLineRow}:I{lastLineRow})"
                : "=0";
            ws.Cell(row, 9).Style.NumberFormat.Format = MoneyFormat;
            StyleSubtotalRow(ws, row, 9);

            apuTotalRowByItem[item.Id] = row;
            row += 2;
        }

        return apuTotalRowByItem;
    }

    private static (List<(string Code, string Name, int Row)> ChapterRows, int DirectTotalRow, Dictionary<Guid, int> ItemRowsByItemId) PopulateBudgetSheet(
        IXLWorksheet ws,
        ProfessionalExcelExportPayload payload,
        Dictionary<Guid, int> apuRowByItem)
    {
        var tree = payload.ProfessionalBudget.DirectBudget;
        var baseCcy = tree.BaseCurrencyCode;
        var secCcy = tree.SecondaryCurrencyCode;
        var chapterRows = new List<(string Code, string Name, int Row)>();
        var itemRowsByItemId = new Dictionary<Guid, int>();

        WriteSheetBanner(ws, "02 · PRESUPUESTO DETALLADO DE OBRA", $"{payload.Project.Code} · {tree.VersionCode}", 9);

        var row = 4;
        WriteTableHeader(ws, row, [
            "Código", "Nivel", "Descripción", "Unid.", "Cantidad",
            $"P. Unit. ({baseCcy})", $"Subtotal ({baseCcy})", $"Subtotal ({secCcy})", "Incidencia %"
        ]);
        row++;

        // Pre-pass to know where the grand direct total row will land for incidence formulas
        var estimatedRows = 0;
        foreach (var ch in tree.Chapters)
        {
            estimatedRows += 1; // chapter row
            foreach (var sub in ch.SubChapters)
            {
                estimatedRows += 1 + sub.Items.Count; // subchapter row + items
            }
        }
        var grandDirectRow = row + estimatedRows;

        var chapterSubtotalCells = new List<string>();

        foreach (var ch in tree.Chapters)
        {
            var chRow = row;
            ws.Cell(chRow, 1).Value = ch.Code;
            ws.Cell(chRow, 2).Value = "RUBRO";
            ws.Cell(chRow, 3).Value = ch.Name;
            row++;

            var subSubtotalCells = new List<string>();
            foreach (var sub in ch.SubChapters)
            {
                var subRow = row;
                ws.Cell(subRow, 1).Value = sub.Code;
                ws.Cell(subRow, 2).Value = "SUBRUBRO";
                ws.Cell(subRow, 3).Value = sub.Name;
                row++;

                var firstItemRow = row;
                foreach (var item in sub.Items)
                {
                    ws.Cell(row, 1).Value = item.Code;
                    ws.Cell(row, 2).Value = "ÍTEM";
                    ws.Cell(row, 3).Value = item.Name;
                    ws.Cell(row, 4).Value = item.Unit;
                    ws.Cell(row, 5).Value = item.TakeoffQuantity;
                    ws.Cell(row, 5).Style.NumberFormat.Format = QtyFormat;

                    if (apuRowByItem.TryGetValue(item.Id, out var apuRow))
                    {
                        ws.Cell(row, 6).FormulaA1 = $"='03_APU'!I{apuRow}";
                    }
                    else
                    {
                        ws.Cell(row, 6).Value = item.ItemDirectUnitCost;
                    }
                    ws.Cell(row, 6).Style.NumberFormat.Format = MoneyFormat;

                    ws.Cell(row, 7).FormulaA1 = $"=ROUND(E{row}*F{row},2)";
                    ws.Cell(row, 7).Style.NumberFormat.Format = MoneyFormat;
                    ws.Cell(row, 8).FormulaA1 = $"=ROUND(G{row}/'01_Resumen'!$B$6,2)";
                    ws.Cell(row, 8).Style.NumberFormat.Format = MoneyFormat;
                    ws.Cell(row, 9).FormulaA1 = $"=IF($G${grandDirectRow}=0,0,G{row}/$G${grandDirectRow})";
                    ws.Cell(row, 9).Style.NumberFormat.Format = PercentFormat;
                    StyleDataRow(ws, row, 9);
                    itemRowsByItemId[item.Id] = row;
                    row++;
                }

                var lastItemRow = row - 1;
                ws.Cell(subRow, 7).FormulaA1 = lastItemRow >= firstItemRow
                    ? $"=SUM(G{firstItemRow}:G{lastItemRow})"
                    : "=0";
                ws.Cell(subRow, 7).Style.NumberFormat.Format = MoneyFormat;
                ws.Cell(subRow, 8).FormulaA1 = lastItemRow >= firstItemRow
                    ? $"=SUM(H{firstItemRow}:H{lastItemRow})"
                    : "=0";
                ws.Cell(subRow, 8).Style.NumberFormat.Format = MoneyFormat;
                ws.Cell(subRow, 9).FormulaA1 = $"=IF($G${grandDirectRow}=0,0,G{subRow}/$G${grandDirectRow})";
                ws.Cell(subRow, 9).Style.NumberFormat.Format = PercentFormat;
                StyleDataRow(ws, subRow, 9);
                ws.Row(subRow).Style.Font.Bold = true;

                subSubtotalCells.Add($"G{subRow}");
            }

            ws.Cell(chRow, 7).FormulaA1 = subSubtotalCells.Count > 0
                ? $"=SUM({string.Join(",", subSubtotalCells)})"
                : "=0";
            ws.Cell(chRow, 7).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(chRow, 8).FormulaA1 = subSubtotalCells.Count > 0
                ? $"=SUM({string.Join(",", subSubtotalCells.Select(c => $"H{c[1..]}"))})"
                : "=0";
            ws.Cell(chRow, 8).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(chRow, 9).FormulaA1 = $"=IF($G${grandDirectRow}=0,0,G{chRow}/$G${grandDirectRow})";
            ws.Cell(chRow, 9).Style.NumberFormat.Format = PercentFormat;
            StyleSubtotalRow(ws, chRow, 9);

            chapterRows.Add((ch.Code, ch.Name, chRow));
            chapterSubtotalCells.Add($"G{chRow}");
        }

        // Grand Direct Total Row (guaranteed == grandDirectRow)
        ws.Cell(row, 1).Value = "TOTAL";
        ws.Cell(row, 3).Value = "TOTAL COSTO DIRECTO DE OBRA";
        ws.Cell(row, 7).FormulaA1 = chapterSubtotalCells.Count > 0
            ? $"=SUM({string.Join(",", chapterSubtotalCells)})"
            : "=0";
        ws.Cell(row, 7).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 8).FormulaA1 = chapterRows.Count > 0
            ? $"=SUM({string.Join(",", chapterRows.Select(c => $"H{c.Row}"))})"
            : "=0";
        ws.Cell(row, 8).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 9).FormulaA1 = chapterSubtotalCells.Count > 0
            ? $"=SUM({string.Join(",", chapterRows.Select(c => $"I{c.Row}"))})"
            : "=0";
        ws.Cell(row, 9).Style.NumberFormat.Format = PercentFormat;
        StyleTotalRow(ws, row, 9);

        return (chapterRows, row, itemRowsByItemId);
    }

    private sealed record IndirectSheetRefs(
        int IndirectTotalRow,
        int FeesRow,
        int PensionRow,
        int CollegeRow);

    private static IndirectSheetRefs PopulateIndirectsSheet(
        IXLWorksheet ws,
        ProfessionalExcelExportPayload payload,
        int budgetDirectTotalRow)
    {
        var prof = payload.ProfessionalBudget;
        var baseCcy = prof.DirectBudget.BaseCurrencyCode;

        WriteSheetBanner(ws, "05 · COSTOS INDIRECTOS, HONORARIOS Y APORTES", $"{payload.Project.Code} · {prof.DirectBudget.VersionCode}", 6);

        ws.Cell(3, 1).Value = "Base Costo Directo de Obra";
        ws.Cell(3, 1).Style.Font.Bold = true;
        ws.Cell(3, 2).FormulaA1 = $"='02_Presupuesto'!G{budgetDirectTotalRow}";
        ws.Cell(3, 2).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(3, 2).Style.Font.Bold = true;

        var row = 5;
        WriteTableHeader(ws, row, [
            "Código", "Categoría", "Descripción", "Modo Cálculo", "Parámetro (% / Fijo)", $"Importe ({baseCcy})"
        ]);
        row++;

        var firstIndRow = row;
        foreach (var ind in prof.IndirectCostItems.OrderBy(i => i.ApplicationOrder))
        {
            ws.Cell(row, 1).Value = ind.Code;
            ws.Cell(row, 2).Value = DocumentLabels.IndirectCategoryLabel(ind.Category);
            ws.Cell(row, 3).Value = ind.Description;
            ws.Cell(row, 4).Value = DocumentLabels.CalculationModeLabel(ind.CalculationMode);

            if (string.Equals(ind.CalculationMode, "PERCENTAGE_OF_DIRECT", StringComparison.OrdinalIgnoreCase))
            {
                ws.Cell(row, 5).Value = ind.Value / 100m;
                ws.Cell(row, 5).Style.NumberFormat.Format = PercentFormat;
                ws.Cell(row, 6).FormulaA1 = $"=ROUND($B$3*E{row},2)";
            }
            else if (string.Equals(ind.CalculationMode, "PERCENTAGE_OF_SUBTOTAL", StringComparison.OrdinalIgnoreCase))
            {
                ws.Cell(row, 5).Value = ind.Value / 100m;
                ws.Cell(row, 5).Style.NumberFormat.Format = PercentFormat;
                ws.Cell(row, 6).FormulaA1 = row == firstIndRow
                    ? $"=ROUND($B$3*E{row},2)"
                    : $"=ROUND(($B$3+SUM($F${firstIndRow}:F{row - 1}))*E{row},2)";
            }
            else
            {
                ws.Cell(row, 5).Value = ind.Value;
                ws.Cell(row, 5).Style.NumberFormat.Format = MoneyFormat;
                ws.Cell(row, 6).FormulaA1 = $"=E{row}";
            }

            ws.Cell(row, 6).Style.NumberFormat.Format = MoneyFormat;
            StyleDataRow(ws, row, 6);
            row++;
        }

        var lastIndRow = row - 1;
        var indirectTotalRow = row;
        ws.Cell(row, 1).Value = "IND-TOT";
        ws.Cell(row, 3).Value = "TOTAL COSTOS INDIRECTOS";
        ws.Cell(row, 6).FormulaA1 = lastIndRow >= firstIndRow
            ? $"=SUM(F{firstIndRow}:F{lastIndRow})"
            : "=0";
        ws.Cell(row, 6).Style.NumberFormat.Format = MoneyFormat;
        StyleSubtotalRow(ws, row, 6);
        row++;

        var workSubtotalRow = row;
        ws.Cell(row, 1).Value = "SUB-OBRA";
        ws.Cell(row, 3).Value = "SUBTOTAL OBRA (DIRECTO + INDIRECTOS)";
        ws.Cell(row, 6).FormulaA1 = $"=$B$3+F{indirectTotalRow}";
        ws.Cell(row, 6).Style.NumberFormat.Format = MoneyFormat;
        StyleSubtotalRow(ws, row, 6);
        row += 2;

        // Fees & Contributions Section
        var cfg = prof.FeeConfig;
        var feeRow = row;
        ws.Cell(row, 1).Value = "HON-PROF";
        ws.Cell(row, 2).Value = "Honorarios";
        ws.Cell(row, 3).Value = $"Honorarios Profesionales ({DocumentLabels.CalculationModeLabel(cfg.FeeBase)})";
        ws.Cell(row, 4).Value = DocumentLabels.CalculationModeLabel(cfg.FeeMode);
        if (string.Equals(cfg.FeeMode, "PERCENTAGE", StringComparison.OrdinalIgnoreCase))
        {
            var baseRef = string.Equals(cfg.FeeBase, "DIRECT_COST", StringComparison.OrdinalIgnoreCase)
                ? "$B$3"
                : $"$F${workSubtotalRow}";
            ws.Cell(row, 5).Value = cfg.FeeValue / 100m;
            ws.Cell(row, 5).Style.NumberFormat.Format = PercentFormat;
            ws.Cell(row, 6).FormulaA1 = $"=ROUND({baseRef}*E{row},2)";
        }
        else
        {
            ws.Cell(row, 5).Value = cfg.FeeValue;
            ws.Cell(row, 5).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 6).FormulaA1 = $"=E{row}";
        }
        ws.Cell(row, 6).Style.NumberFormat.Format = MoneyFormat;
        StyleDataRow(ws, row, 6);
        row++;

        var pensionRow = row;
        ws.Cell(row, 1).Value = "AP-PREV";
        ws.Cell(row, 2).Value = "Aportes";
        ws.Cell(row, 3).Value = "Aportes Previsionales";
        ws.Cell(row, 4).Value = DocumentLabels.CalculationModeLabel(cfg.PensionContributionMode);
        WriteContributionFormula(ws, row, cfg.PensionContributionMode, cfg.PensionContributionValue, feeRow, workSubtotalRow);
        StyleDataRow(ws, row, 6);
        row++;

        var collegeRow = row;
        ws.Cell(row, 1).Value = "AP-COL";
        ws.Cell(row, 2).Value = "Aportes";
        ws.Cell(row, 3).Value = "Aportes Colegiales";
        ws.Cell(row, 4).Value = DocumentLabels.CalculationModeLabel(cfg.CollegeContributionMode);
        WriteContributionFormula(ws, row, cfg.CollegeContributionMode, cfg.CollegeContributionValue, feeRow, workSubtotalRow);
        StyleDataRow(ws, row, 6);
        row++;

        var totalFeesRow = row;
        ws.Cell(row, 1).Value = "HON-TOT";
        ws.Cell(row, 3).Value = "TOTAL HONORARIOS Y APORTES";
        ws.Cell(row, 6).FormulaA1 = $"=SUM(F{feeRow}:F{collegeRow})";
        ws.Cell(row, 6).Style.NumberFormat.Format = MoneyFormat;
        StyleTotalRow(ws, row, 6);

        return new IndirectSheetRefs(indirectTotalRow, feeRow, pensionRow, collegeRow);
    }

    private static void WriteContributionFormula(
        IXLWorksheet ws,
        int row,
        string mode,
        decimal value,
        int feeRow,
        int workSubtotalRow)
    {
        if (string.Equals(mode, "PERCENTAGE_OF_FEES", StringComparison.OrdinalIgnoreCase))
        {
            ws.Cell(row, 5).Value = value / 100m;
            ws.Cell(row, 5).Style.NumberFormat.Format = PercentFormat;
            ws.Cell(row, 6).FormulaA1 = $"=ROUND($F${feeRow}*E{row},2)";
        }
        else if (string.Equals(mode, "PERCENTAGE_OF_WORK", StringComparison.OrdinalIgnoreCase))
        {
            ws.Cell(row, 5).Value = value / 100m;
            ws.Cell(row, 5).Style.NumberFormat.Format = PercentFormat;
            ws.Cell(row, 6).FormulaA1 = $"=ROUND($F${workSubtotalRow}*E{row},2)";
        }
        else
        {
            ws.Cell(row, 5).Value = value;
            ws.Cell(row, 5).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 6).FormulaA1 = $"=E{row}";
        }
        ws.Cell(row, 6).Style.NumberFormat.Format = MoneyFormat;
    }

    private static void PopulateSummarySheet(
        IXLWorksheet ws,
        ProfessionalExcelExportPayload payload,
        List<(string Code, string Name, int Row)> chapterRows,
        IndirectSheetRefs indRefs)
    {
        var project = payload.Project;
        var tree = payload.ProfessionalBudget.DirectBudget;
        var baseCcy = tree.BaseCurrencyCode;
        var secCcy = tree.SecondaryCurrencyCode;

        WriteSheetBanner(ws, "01 · RESUMEN EJECUTIVO DE PRESUPUESTO", $"{project.Code} · {project.Name}", 5);

        ws.Cell(3, 1).Value = "Estudio";
        ws.Cell(3, 2).Value = payload.Studio?.StudioName ?? "Estudio de Arquitectura";
        ws.Cell(4, 1).Value = "Comitente";
        ws.Cell(4, 2).Value = project.ClientName;
        ws.Cell(5, 1).Value = "Obra / Ubicación";
        ws.Cell(5, 2).Value = $"{project.Name} — {project.Location}";
        ws.Cell(6, 1).Value = $"Tipo de Cambio ({tree.AppliedExchangeRateType})";
        ws.Cell(6, 2).Value = tree.AppliedExchangeRateValue;
        ws.Cell(6, 2).Style.NumberFormat.Format = RateFormat;
        ws.Cell(6, 3).Value = $"Fecha TC: {tree.AppliedExchangeRateDate:yyyy-MM-dd}";
        ws.Cell(6, 4).Value = $"Monedas: {baseCcy} / {secCcy}";
        ws.Range("A3:A6").Style.Font.Bold = true;

        var row = 8;
        WriteTableHeader(ws, row, [
            "Código", "Rubro / Concepto", $"Importe ({baseCcy})", $"Equiv. ({secCcy})", "Incidencia %"
        ]);
        row++;

        var firstChapterRow = row;
        var directTotalRow = firstChapterRow + chapterRows.Count;

        foreach (var ch in chapterRows)
        {
            ws.Cell(row, 1).Value = ch.Code;
            ws.Cell(row, 2).Value = ch.Name;
            ws.Cell(row, 3).FormulaA1 = $"='02_Presupuesto'!G{ch.Row}";
            ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 4).FormulaA1 = $"='02_Presupuesto'!H{ch.Row}";
            ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 5).FormulaA1 = $"=IF($C${directTotalRow}=0,0,C{row}/$C${directTotalRow})";
            ws.Cell(row, 5).Style.NumberFormat.Format = PercentFormat;
            StyleDataRow(ws, row, 5);
            row++;
        }

        // Direct Total Row
        ws.Cell(row, 1).Value = "SUB-DIR";
        ws.Cell(row, 2).Value = "SUBTOTAL COSTO DIRECTO DE OBRA";
        ws.Cell(row, 3).FormulaA1 = chapterRows.Count > 0
            ? $"=SUM(C{firstChapterRow}:C{row - 1})"
            : "=0";
        ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 4).FormulaA1 = chapterRows.Count > 0
            ? $"=SUM(D{firstChapterRow}:D{row - 1})"
            : "=0";
        ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 5).FormulaA1 = chapterRows.Count > 0
            ? $"=SUM(E{firstChapterRow}:E{row - 1})"
            : "=0";
        ws.Cell(row, 5).Style.NumberFormat.Format = PercentFormat;
        StyleSubtotalRow(ws, row, 5);
        row++;

        // Indirect Costs Row
        var indRow = row;
        ws.Cell(row, 1).Value = "IND-TOT";
        ws.Cell(row, 2).Value = "Costos Indirectos (ver hoja 05_Indirectos_Honorarios)";
        ws.Cell(row, 3).FormulaA1 = $"='05_Indirectos_Honorarios'!F{indRefs.IndirectTotalRow}";
        ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 4).FormulaA1 = $"=ROUND(C{row}/$B$6,2)";
        ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
        StyleDataRow(ws, row, 5);
        row++;

        // Work Subtotal Row
        var workSubRow = row;
        ws.Cell(row, 1).Value = "SUB-OBRA";
        ws.Cell(row, 2).Value = "SUBTOTAL GENERAL DE OBRA";
        ws.Cell(row, 3).FormulaA1 = $"=C{directTotalRow}+C{indRow}";
        ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 4).FormulaA1 = $"=D{directTotalRow}+D{indRow}";
        ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
        StyleSubtotalRow(ws, row, 5);
        row++;

        // Fees & Contributions
        var feesRow = row;
        ws.Cell(row, 1).Value = "HON-PROF";
        ws.Cell(row, 2).Value = "Honorarios Profesionales";
        ws.Cell(row, 3).FormulaA1 = $"='05_Indirectos_Honorarios'!F{indRefs.FeesRow}";
        ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 4).FormulaA1 = $"=ROUND(C{row}/$B$6,2)";
        ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
        StyleDataRow(ws, row, 5);
        row++;

        var pensionRow = row;
        ws.Cell(row, 1).Value = "AP-PREV";
        ws.Cell(row, 2).Value = "Aportes Previsionales";
        ws.Cell(row, 3).FormulaA1 = $"='05_Indirectos_Honorarios'!F{indRefs.PensionRow}";
        ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 4).FormulaA1 = $"=ROUND(C{row}/$B$6,2)";
        ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
        StyleDataRow(ws, row, 5);
        row++;

        var collegeRow = row;
        ws.Cell(row, 1).Value = "AP-COL";
        ws.Cell(row, 2).Value = "Aportes Colegiales";
        ws.Cell(row, 3).FormulaA1 = $"='05_Indirectos_Honorarios'!F{indRefs.CollegeRow}";
        ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 4).FormulaA1 = $"=ROUND(C{row}/$B$6,2)";
        ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
        StyleDataRow(ws, row, 5);
        row++;

        // Grand Total
        ws.Cell(row, 1).Value = "TOTAL";
        ws.Cell(row, 2).Value = "TOTAL GENERAL PRESUPUESTADO";
        ws.Cell(row, 3).FormulaA1 = $"=SUM(C{workSubRow},C{feesRow}:C{collegeRow})";
        ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 4).FormulaA1 = $"=SUM(D{workSubRow},D{feesRow}:D{collegeRow})";
        ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
        StyleTotalRow(ws, row, 5);
    }

    private static void PopulateExplosionSheet(
        IXLWorksheet ws,
        ProfessionalExcelExportPayload payload)
    {
        var exp = payload.Explosion;
        var baseCcy = exp.BaseCurrencyCode;
        var secCcy = exp.SecondaryCurrencyCode;

        WriteSheetBanner(ws, "04 · EXPLOSIÓN CONSOLIDADA DE INSUMOS", $"{payload.Project.Code} · {exp.VersionCode}", 12);

        var row = 4;
        WriteTableHeader(ws, row, [
            "Código", "Tipo", "Insumo", "Unid.", "Cant. Neta", "Desperdicio",
            "Cant. Bruta", $"P. Unit. ({baseCcy})", $"Total ({baseCcy})", $"Total ({secCcy})",
            "Incidencia %", "Clase ABC"
        ]);
        row++;

        var firstRow = row;
        var totalRow = firstRow + exp.Resources.Count;

        foreach (var r in exp.Resources)
        {
            ws.Cell(row, 1).Value = r.ResourceCode;
            ws.Cell(row, 2).Value = DocumentLabels.ResourceTypeLabel(r.ResourceType);
            ws.Cell(row, 3).Value = r.ResourceName;
            ws.Cell(row, 4).Value = r.Unit;
            ws.Cell(row, 5).Value = r.NetQuantity;
            ws.Cell(row, 5).Style.NumberFormat.Format = QtyFormat;
            ws.Cell(row, 6).Value = r.WasteQuantity;
            ws.Cell(row, 6).Style.NumberFormat.Format = QtyFormat;
            ws.Cell(row, 7).FormulaA1 = $"=E{row}+F{row}";
            ws.Cell(row, 7).Style.NumberFormat.Format = QtyFormat;
            ws.Cell(row, 8).Value = r.GrossQuantity > 0m ? r.TotalCostBase / r.GrossQuantity : r.WeightedUnitPriceBase;
            ws.Cell(row, 8).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 9).FormulaA1 = $"=ROUND(G{row}*H{row},2)";
            ws.Cell(row, 9).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 10).FormulaA1 = $"=ROUND(I{row}/'01_Resumen'!$B$6,2)";
            ws.Cell(row, 10).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 11).FormulaA1 = $"=IF($I${totalRow}=0,0,I{row}/$I${totalRow})";
            ws.Cell(row, 11).Style.NumberFormat.Format = PercentFormat;
            ws.Cell(row, 12).Value = r.AbcClass;
            StyleDataRow(ws, row, 12);
            row++;
        }

        ws.Cell(row, 1).Value = "TOTAL";
        ws.Cell(row, 3).Value = "TOTAL EXPLOSIÓN DE INSUMOS";
        ws.Cell(row, 9).FormulaA1 = exp.Resources.Count > 0 ? $"=SUM(I{firstRow}:I{row - 1})" : "=0";
        ws.Cell(row, 9).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 10).FormulaA1 = exp.Resources.Count > 0 ? $"=SUM(J{firstRow}:J{row - 1})" : "=0";
        ws.Cell(row, 10).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 11).FormulaA1 = exp.Resources.Count > 0 ? $"=SUM(K{firstRow}:K{row - 1})" : "=0";
        ws.Cell(row, 11).Style.NumberFormat.Format = PercentFormat;
        StyleTotalRow(ws, row, 12);
    }

    private static void PopulateControlAndCurveSheet(
        IXLWorksheet ws,
        ProfessionalExcelExportPayload payload,
        Dictionary<Guid, int> itemRowsByItemId)
    {
        var baseCcy = payload.VarianceReport.BaseCurrencyCode;

        WriteSheetBanner(ws, "06 · CONTROL REAL (DESVIACIONES) Y CURVA DE INVERSIÓN", $"{payload.Project.Code} · {payload.VarianceReport.VersionCode}", 11);

        // Part A: Item Variance Table
        var row = 4;
        WriteTableHeader(ws, row, [
            "Código", "Ítem", $"Presupuestado ({baseCcy})", $"Abonado Real ({baseCcy})",
            $"Desvío ({baseCcy})", "Desvío %", "Estado"
        ]);
        row++;

        var varFirst = row;
        var items = payload.VarianceReport.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .ToList();

        foreach (var item in items)
        {
            ws.Cell(row, 1).Value = item.Code;
            ws.Cell(row, 2).Value = item.Name;
            if (itemRowsByItemId.TryGetValue(item.ItemId, out var budgetItemRow))
            {
                ws.Cell(row, 3).FormulaA1 = $"='02_Presupuesto'!G{budgetItemRow}";
            }
            else
            {
                ws.Cell(row, 3).Value = item.BudgetedAmountPrimary;
            }
            ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 4).Value = item.ActualPaidAmountPrimary;
            ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 5).FormulaA1 = $"=D{row}-C{row}";
            ws.Cell(row, 5).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 6).FormulaA1 = $"=IF(C{row}=0,0,E{row}/C{row})";
            ws.Cell(row, 6).Style.NumberFormat.Format = PercentFormat;
            ws.Cell(row, 7).Value = DocumentLabels.VarianceStatusLabel(item.VarianceStatus);
            StyleDataRow(ws, row, 7);
            row++;
        }

        ws.Cell(row, 1).Value = "TOTAL";
        ws.Cell(row, 2).Value = "CONSOLIDADO DESVIACIÓN ECONÓMICA";
        ws.Cell(row, 3).FormulaA1 = items.Count > 0 ? $"=SUM(C{varFirst}:C{row - 1})" : "=0";
        ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 4).FormulaA1 = items.Count > 0 ? $"=SUM(D{varFirst}:D{row - 1})" : "=0";
        ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 5).FormulaA1 = $"=D{row}-C{row}";
        ws.Cell(row, 5).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 6).FormulaA1 = $"=IF(C{row}=0,0,E{row}/C{row})";
        ws.Cell(row, 6).Style.NumberFormat.Format = PercentFormat;
        StyleTotalRow(ws, row, 7);

        // Part B: Investment Curve Monthly Table with cumulative formulas
        row += 3;
        ws.Cell(row, 1).Value = "CURVA DE INVERSIÓN MENSUAL (CURVA S)";
        ws.Cell(row, 1).Style.Font.Bold = true;
        row++;

        WriteTableHeader(ws, row, [
            "Período", "Factor Índice", "Plan. Mes", "Plan. Acum.", "Ajust. Mes", "Ajust. Acum.",
            "Cert. Mes", "Cert. Acum.", "Abon. Mes", "Abon. Acum.", "Desvío Real-Plan"
        ]);
        row++;

        var curveFirst = row;
        var points = payload.InvestmentCurve.Points;
        foreach (var pt in points)
        {
            ws.Cell(row, 1).Value = pt.PeriodCode;
            ws.Cell(row, 2).Value = pt.IndexFactorApplied;
            ws.Cell(row, 2).Style.NumberFormat.Format = RateFormat;
            ws.Cell(row, 3).Value = pt.PlannedMonthly;
            ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 4).FormulaA1 = $"=SUM($C${curveFirst}:C{row})";
            ws.Cell(row, 4).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 5).FormulaA1 = $"=ROUND(C{row}*B{row},2)";
            ws.Cell(row, 5).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 6).FormulaA1 = $"=SUM($E${curveFirst}:E{row})";
            ws.Cell(row, 6).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 7).Value = pt.CertifiedMonthly;
            ws.Cell(row, 7).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 8).FormulaA1 = $"=SUM($G${curveFirst}:G{row})";
            ws.Cell(row, 8).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 9).Value = pt.ActualPaidMonthly;
            ws.Cell(row, 9).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 10).FormulaA1 = $"=SUM($I${curveFirst}:I{row})";
            ws.Cell(row, 10).Style.NumberFormat.Format = MoneyFormat;
            ws.Cell(row, 11).FormulaA1 = $"=J{row}-D{row}";
            ws.Cell(row, 11).Style.NumberFormat.Format = MoneyFormat;
            StyleDataRow(ws, row, 11);
            row++;
        }

        ws.Cell(row, 1).Value = "TOTAL";
        ws.Cell(row, 3).FormulaA1 = points.Count > 0 ? $"=SUM(C{curveFirst}:C{row - 1})" : "=0";
        ws.Cell(row, 3).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 5).FormulaA1 = points.Count > 0 ? $"=SUM(E{curveFirst}:E{row - 1})" : "=0";
        ws.Cell(row, 5).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 7).FormulaA1 = points.Count > 0 ? $"=SUM(G{curveFirst}:G{row - 1})" : "=0";
        ws.Cell(row, 7).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 9).FormulaA1 = points.Count > 0 ? $"=SUM(I{curveFirst}:I{row - 1})" : "=0";
        ws.Cell(row, 9).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(row, 11).FormulaA1 = $"=I{row}-C{row}";
        ws.Cell(row, 11).Style.NumberFormat.Format = MoneyFormat;
        StyleTotalRow(ws, row, 11);

        // Part C: Constructive Schedule (CPM, Crews, Rounding Slack & Labor Man-Hours) with live Excel formulas
        if (payload.Gantt is { Tasks.Count: > 0 } gantt)
        {
            row += 3;
            var workweekLabel = gantt.IncludeSaturdays ? "Lun–Sáb" : "Lun–Vie";
            ws.Cell(row, 1).Value =
                $"CRONOGRAMA CONSTRUCTIVO, CUADRILLAS Y RUTA CRÍTICA (CPM · {workweekLabel} · {DocumentLabels.FormatDecimalAr(gantt.WorkdayHours, 2)} h/día)";
            ws.Cell(row, 1).Style.Font.Bold = true;
            row++;

            WriteTableHeader(ws, row, [
                "Código", "Nivel", "Tarea / Rubro", "Oficiales", "Ayudantes",
                "Dur. Bruta (d)", "Σ Dur. Ítems (d)", "Holg. Redondeo (d)",
                "Hs-Hombre Of.", "Hs-Hombre Ay.", "Holgura CPM / Ruta"
            ]);
            row++;

            var summaryParentIds = gantt.Tasks
                .Where(t => t.ParentSummaryTaskId.HasValue)
                .Select(t => t.ParentSummaryTaskId!.Value)
                .ToHashSet();

            var executableTasks = gantt.Tasks
                .Where(t => !summaryParentIds.Contains(t.Id))
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.TaskCode, StringComparer.Ordinal)
                .ToList();

            var workdayHoursLiteral = gantt.WorkdayHours.ToString("0.####", CultureInfo.InvariantCulture);
            var schedFirst = row;

            foreach (var task in executableTasks)
            {
                var schedDays = task.ScheduledDurationDays > 0 ? task.ScheduledDurationDays : task.DurationDays;
                var rawDays = task.RawDurationDays > 0m ? task.RawDurationDays : schedDays;

                ws.Cell(row, 1).Value = task.TaskCode;
                ws.Cell(row, 2).Value = string.Equals(task.TaskLevel, "CHAPTER_SUMMARY", StringComparison.Ordinal) ? "RUBRO" : "ÍTEM";
                ws.Cell(row, 3).Value = task.Name;
                ws.Cell(row, 4).Value = task.AssignedOfficials;
                ws.Cell(row, 5).Value = task.AssignedHelpers;
                ws.Cell(row, 6).Value = rawDays;
                ws.Cell(row, 6).Style.NumberFormat.Format = QtyFormat;
                ws.Cell(row, 7).Value = schedDays;
                ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0";
                ws.Cell(row, 8).FormulaA1 = $"=MAX(0,G{row}-F{row})";
                ws.Cell(row, 8).Style.NumberFormat.Format = QtyFormat;
                ws.Cell(row, 9).FormulaA1 = $"=G{row}*D{row}*{workdayHoursLiteral}";
                ws.Cell(row, 9).Style.NumberFormat.Format = QtyFormat;
                ws.Cell(row, 10).FormulaA1 = $"=G{row}*E{row}*{workdayHoursLiteral}";
                ws.Cell(row, 10).Style.NumberFormat.Format = QtyFormat;
                ws.Cell(row, 11).Value = task.IsCritical
                    ? "CRÍTICA (0 d)"
                    : string.Create(CultureInfo.InvariantCulture, $"NORMAL ({task.TotalFloatDays} d)");
                StyleDataRow(ws, row, 11);
                row++;
            }

            var schedLast = row - 1;
            ws.Cell(row, 1).Value = "TOTAL";
            ws.Cell(row, 3).Value =
                $"CONSOLIDADO CRONOGRAMA (Plazo CPM: {gantt.TotalWorkingDays} d háb. · {gantt.CriticalTaskCount} críticas · Σ Dur. ítems en col. G)";
            ws.Cell(row, 6).FormulaA1 = schedLast >= schedFirst ? $"=SUM(F{schedFirst}:F{schedLast})" : "=0";
            ws.Cell(row, 6).Style.NumberFormat.Format = QtyFormat;
            ws.Cell(row, 7).FormulaA1 = schedLast >= schedFirst ? $"=SUM(G{schedFirst}:G{schedLast})" : "=0";
            ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 8).FormulaA1 = schedLast >= schedFirst ? $"=SUM(H{schedFirst}:H{schedLast})" : "=0";
            ws.Cell(row, 8).Style.NumberFormat.Format = QtyFormat;
            ws.Cell(row, 9).FormulaA1 = schedLast >= schedFirst ? $"=SUM(I{schedFirst}:I{schedLast})" : "=0";
            ws.Cell(row, 9).Style.NumberFormat.Format = QtyFormat;
            ws.Cell(row, 10).FormulaA1 = schedLast >= schedFirst ? $"=SUM(J{schedFirst}:J{schedLast})" : "=0";
            ws.Cell(row, 10).Style.NumberFormat.Format = QtyFormat;
            ws.Cell(row, 11).Value = string.Create(
                CultureInfo.InvariantCulture,
                $"PICO: {gantt.PeakOfficials} OF / {gantt.PeakHelpers} AY");
            StyleTotalRow(ws, row, 11);
        }
    }

    private static void WriteSheetBanner(IXLWorksheet ws, string title, string subtitle, int colSpan)
    {
        var range = ws.Range(1, 1, 1, colSpan);
        range.Merge();
        range.Value = title;
        range.Style.Fill.BackgroundColor = AccentDark;
        range.Style.Font.FontColor = White;
        range.Style.Font.Bold = true;
        range.Style.Font.FontSize = 11;

        var subRange = ws.Range(2, 1, 2, colSpan);
        subRange.Merge();
        subRange.Value = string.Create(CultureInfo.InvariantCulture, $"{subtitle} · ArchiPlan Planilla Técnica");
        subRange.Style.Fill.BackgroundColor = SurfaceBg;
        subRange.Style.Font.FontColor = InkPrimary;
        subRange.Style.Font.FontSize = 8.5;
        subRange.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        subRange.Style.Border.BottomBorderColor = InkPrimary;
    }

    private static void WriteTableHeader(IXLWorksheet ws, int row, string[] headers)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(row, i + 1);
            cell.Value = headers[i].ToUpperInvariant();
            cell.Style.Fill.BackgroundColor = HeaderBg;
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 8.5;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = InkPrimary;
        }
    }

    private static void StyleDataRow(IXLWorksheet ws, int row, int colCount)
    {
        var range = ws.Range(row, 1, row, colCount);
        range.Style.Fill.BackgroundColor = White;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorderColor = BorderLight;
        range.Style.Border.OutsideBorderColor = BorderLight;
    }

    private static void StyleSubtotalRow(IXLWorksheet ws, int row, int colCount)
    {
        var range = ws.Range(row, 1, row, colCount);
        range.Style.Fill.BackgroundColor = SurfaceBg;
        range.Style.Font.Bold = true;
        range.Style.Border.TopBorder = XLBorderStyleValues.Thin;
        range.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        range.Style.Border.TopBorderColor = InkPrimary;
        range.Style.Border.BottomBorderColor = InkPrimary;
    }

    private static void StyleTotalRow(IXLWorksheet ws, int row, int colCount)
    {
        var range = ws.Range(row, 1, row, colCount);
        range.Style.Fill.BackgroundColor = AccentDark;
        range.Style.Font.FontColor = White;
        range.Style.Font.Bold = true;
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
        range.Style.Border.OutsideBorderColor = InkPrimary;
    }

    private static void ConfigureSheetPrintAndWidths(
        IXLWorksheet ws,
        int[] columnWidths,
        int[] wrapTextColumns)
    {
        ws.SheetView.FreezeRows(4);

        for (var i = 0; i < columnWidths.Length; i++)
        {
            ws.Column(i + 1).Width = columnWidths[i];
        }

        foreach (var col in wrapTextColumns)
        {
            ws.Column(col).Style.Alignment.WrapText = true;
        }

        ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
        ws.PageSetup.FitToPages(1, 0);
        ws.PageSetup.Margins.Top = 0.4;
        ws.PageSetup.Margins.Bottom = 0.4;
        ws.PageSetup.Margins.Left = 0.35;
        ws.PageSetup.Margins.Right = 0.35;
        ws.PageSetup.SetRowsToRepeatAtTop(1, 4);
    }
}

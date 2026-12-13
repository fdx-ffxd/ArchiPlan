using System.Globalization;

namespace ArchBudget.Infrastructure.Exports;

internal static class DocumentLabels
{
    public static readonly CultureInfo ArCulture = CultureInfo.GetCultureInfo("es-AR");

    public static string ResourceTypeLabel(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "Otros";
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "MATERIAL" or "MAT" => "Material",
            "LABOR" or "MO" => "Mano de Obra",
            "EQUIPMENT" or "EQ" => "Equipo",
            "SUBCONTRACT" or "SC" => "Subcontrato",
            _ => FormatTitleCase(raw)
        };
    }

    public static string IndirectCategoryLabel(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return "Otros";
        }

        return category.Trim().ToUpperInvariant() switch
        {
            "GASTOS_GENERALES" => "Gastos Generales",
            "BENEFICIO" => "Beneficio",
            "IMPUESTOS" => "Impuestos",
            "IMPREVISTOS" => "Imprevistos",
            "FINANCIEROS" => "Financieros",
            "OTROS" => "Otros",
            _ => FormatTitleCase(category)
        };
    }

    public static string CalculationModeLabel(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode))
        {
            return "-";
        }

        return mode.Trim().ToUpperInvariant() switch
        {
            "PERCENTAGE_OF_DIRECT" or "PERCENTAGEOFDIRECT" => "% s/ Directo",
            "PERCENTAGE_OF_SUBTOTAL" or "PERCENTAGEOFSUBTOTAL" => "% s/ Subtotal",
            "FIXED_AMOUNT" or "FIXEDAMOUNT" or "FIXED_GLOBAL" or "FIXEDGLOBAL" => "Monto Fijo",
            "PERCENTAGE" or "PERCENTAGE_OF_WORK" or "PERCENTAGEOFWORK" => "% s/ Obra",
            "PERCENTAGE_OF_FEES" or "PERCENTAGEOFFEES" => "% s/ Honorarios",
            "DIRECT_PLUS_INDIRECT" or "DIRECTPLUSINDIRECT" => "Directo + Indirectos",
            "DIRECT_ONLY" or "DIRECTONLY" or "DIRECT_COST" or "DIRECTCOST" => "Solo Directo",
            _ => FormatTitleCase(mode)
        };
    }

    public static string VarianceStatusLabel(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return "Sin Ejecución";
        }

        return status.Trim().ToUpperInvariant() switch
        {
            "SOBRECOSTO" => "Sobrecosto",
            "AHORRO" => "Ahorro",
            "EN_PRESUPUESTO" => "En Presupuesto",
            "SIN_EJECUCION" => "Sin Ejecución",
            _ => FormatTitleCase(status)
        };
    }

    public static string FormatDecimalAr(decimal value, int decimals) =>
        value.ToString($"N{decimals}", ArCulture);

    private static string FormatTitleCase(string raw)
    {
        var normalized = raw.Replace('_', ' ').Trim().ToLower(ArCulture);
        return ArCulture.TextInfo.ToTitleCase(normalized);
    }
}

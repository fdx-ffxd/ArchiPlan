using System.Globalization;
using System.Text;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Catalog;

public static class CatalogSqlExporter
{
    public static string GenerateScript(IEnumerable<CatalogResource> resources, string scope, DateTimeOffset exportedAtUtc) =>
        GenerateScript(resources, items: null, scope, exportedAtUtc);

    public static string GenerateScript(
        IEnumerable<CatalogResource> resources,
        IEnumerable<(string TemplateCode, CatalogItem Item)>? items,
        string scope,
        DateTimeOffset exportedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(resources);

        var sb = new StringBuilder();
        sb.AppendLine("-- ArchiPlan Master Catalog SQL Export (Schema v1.0)");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"-- Scope: {scope} | ExportedAtUtc: {exportedAtUtc:O}"));
        sb.AppendLine("BEGIN;");

        foreach (var resource in resources.OrderBy(r => r.Code, StringComparer.Ordinal))
        {
            var code = EscapeSql(resource.Code);
            var type = EscapeSql(resource.Type.ToString());
            var name = EscapeSql(resource.Name);
            var unit = EscapeSql(resource.Unit);
            var currency = EscapeSql(resource.CurrencyCode);
            var price = resource.UnitPrice.ToString("F4", CultureInfo.InvariantCulture);
            var effectiveDate = resource.EffectiveDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            sb.AppendLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"INSERT INTO catalog_resources (code, type, name, unit, currency_code, unit_price, effective_date) VALUES ('{code}', '{type}', '{name}', '{unit}', '{currency}', {price}, '{effectiveDate}') ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name, unit = EXCLUDED.unit, currency_code = EXCLUDED.currency_code, unit_price = EXCLUDED.unit_price, effective_date = EXCLUDED.effective_date;"));
        }

        if (items is not null)
        {
            foreach (var (templateCode, item) in items
                .OrderBy(x => x.TemplateCode, StringComparer.Ordinal)
                .ThenBy(x => x.Item.Code, StringComparer.Ordinal))
            {
                var srcRefSql = item.SourceReferenceCode is null
                    ? "NULL"
                    : $"'{EscapeSql(item.SourceReferenceCode)}'";
                var trade = EscapeSql(item.LaborTrade);
                var crew = EscapeSql(item.CrewComposition);
                var stdHours = item.StandardLaborHoursPerUnit.ToString("F6", CultureInfo.InvariantCulture);
                var condFactor = item.LaborConditioningFactor.ToString("F6", CultureInfo.InvariantCulture);
                var condNotes = EscapeSql(item.LaborConditioningNotes);
                var equipNotes = EscapeSql(item.RequiredEquipmentNotes);
                var escapedTemplate = EscapeSql(templateCode);
                var escapedItemCode = EscapeSql(item.Code);

                sb.AppendLine(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"UPDATE catalog_items SET source_reference_code = {srcRefSql}, labor_trade = '{trade}', crew_composition = '{crew}', standard_labor_hours_per_unit = {stdHours}, labor_conditioning_factor = {condFactor}, labor_conditioning_notes = '{condNotes}', required_equipment_notes = '{equipNotes}' FROM catalog_subchapters sc JOIN catalog_chapters ch ON ch.id = sc.chapter_id JOIN catalog_templates t ON t.id = ch.template_id WHERE catalog_items.subchapter_id = sc.id AND t.code = '{escapedTemplate}' AND catalog_items.code = '{escapedItemCode}';"));
            }
        }

        sb.AppendLine("COMMIT;");
        return sb.ToString();
    }

    private static string EscapeSql(string value) =>
        value.Replace("'", "''", StringComparison.Ordinal);
}

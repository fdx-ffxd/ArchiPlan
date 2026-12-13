using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Application.Catalog;

public enum SafeSqlCommandKind
{
    UpsertResource = 1,
    UpdatePrice = 2,
    UpdateItemLaborConditioning = 3
}

public sealed record ParsedSqlResourceCommand(
    SafeSqlCommandKind Kind,
    string Code,
    ResourceType? Type,
    string? Name,
    string? Unit,
    string? CurrencyCode,
    decimal UnitPrice,
    DateOnly EffectiveDate);

public sealed record ParsedSqlItemLaborCommand(
    SafeSqlCommandKind Kind,
    string? TemplateCode,
    string ItemCode,
    string? SourceReferenceCode,
    string LaborTrade,
    string CrewComposition,
    decimal StandardLaborHoursPerUnit,
    decimal LaborConditioningFactor,
    string LaborConditioningNotes,
    string RequiredEquipmentNotes);

public sealed record SafeSqlParseResult(
    bool IsValid,
    IReadOnlyList<ParsedSqlResourceCommand> Commands,
    IReadOnlyList<string> Errors,
    IReadOnlyList<ParsedSqlItemLaborCommand> ItemCommands);

public static partial class SafeCatalogSqlParser
{
    public static SafeSqlParseResult Parse(string? sqlScript)
    {
        var errors = new List<string>();
        var commands = new List<ParsedSqlResourceCommand>();
        var itemCommands = new List<ParsedSqlItemLaborCommand>();

        if (string.IsNullOrWhiteSpace(sqlScript))
        {
            errors.Add("El script SQL no puede estar vacío.");
            return new SafeSqlParseResult(false, commands, errors, itemCommands);
        }

        if (ForbiddenSqlKeywordsRegex().IsMatch(sqlScript))
        {
            errors.Add("El script SQL contiene sentencias o palabras clave prohibidas por la política de seguridad.");
            return new SafeSqlParseResult(false, commands, errors, itemCommands);
        }

        var statements = SplitSafeStatements(sqlScript, errors);
        if (errors.Count > 0)
        {
            return new SafeSqlParseResult(false, commands, errors, itemCommands);
        }

        var lineIndex = 0;
        foreach (var rawStatement in statements)
        {
            lineIndex++;
            var statement = rawStatement.Trim();
            if (statement.Length == 0
                || string.Equals(statement, "BEGIN", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statement, "COMMIT", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (TryParseUpsertStatement(statement, out var upsertCommand, out var upsertError))
            {
                commands.Add(upsertCommand!);
                continue;
            }

            if (upsertError is not null)
            {
                errors.Add($"Sentencia #{lineIndex}: {upsertError}");
                continue;
            }

            if (TryParseUpdateItemLaborStatement(statement, out var itemLaborCommand, out var itemLaborError))
            {
                itemCommands.Add(itemLaborCommand!);
                continue;
            }

            if (itemLaborError is not null)
            {
                errors.Add($"Sentencia #{lineIndex}: {itemLaborError}");
                continue;
            }

            if (TryParseUpdatePriceStatement(statement, out var updateCommand, out var updateError))
            {
                commands.Add(updateCommand!);
                continue;
            }

            errors.Add(
                $"Sentencia #{lineIndex}: {updateError ?? "Formato SQL no permitido. Solo se permiten INSERT ... ON CONFLICT o UPDATE parametrizados sobre catalog_resources / catalog_items."}");
        }

        if (errors.Count == 0 && commands.Count == 0 && itemCommands.Count == 0)
        {
            errors.Add("El script SQL no contiene sentencias válidas de actualización de insumos o ítems.");
        }

        return new SafeSqlParseResult(errors.Count == 0, commands, errors, itemCommands);
    }

    private static List<string> SplitSafeStatements(string sqlScript, List<string> errors)
    {
        var statements = new List<string>();
        var current = new StringBuilder();
        var inSingleQuote = false;

        var lines = sqlScript.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (var rawLine in lines)
        {
            var trimmedLine = rawLine.TrimStart();
            if (!inSingleQuote && trimmedLine.StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }

            for (var i = 0; i < rawLine.Length; i++)
            {
                var ch = rawLine[i];
                if (ch == '\'')
                {
                    if (inSingleQuote && i + 1 < rawLine.Length && rawLine[i + 1] == '\'')
                    {
                        current.Append("''");
                        i++;
                        continue;
                    }

                    inSingleQuote = !inSingleQuote;
                    current.Append(ch);
                }
                else if (ch == ';' && !inSingleQuote)
                {
                    statements.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(ch);
                }
            }

            current.Append(' ');
        }

        if (inSingleQuote)
        {
            errors.Add("Comilla simple sin cerrar en el script SQL.");
        }
        else if (current.ToString().Trim().Length > 0)
        {
            statements.Add(current.ToString());
        }

        return statements;
    }

    private static bool TryParseUpsertStatement(
        string statement,
        out ParsedSqlResourceCommand? command,
        out string? error)
    {
        command = null;
        error = null;

        if (!statement.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var match = UpsertResourceRegex().Match(statement);
        if (!match.Success)
        {
            error = "La sentencia INSERT debe respetar exactamente las columnas permitidas de catalog_resources con ON CONFLICT (code) DO UPDATE.";
            return false;
        }

        var rawCode = UnescapeSqlString(match.Groups["code"].Value);
        var rawType = UnescapeSqlString(match.Groups["type"].Value);
        var rawName = UnescapeSqlString(match.Groups["name"].Value);
        var rawUnit = UnescapeSqlString(match.Groups["unit"].Value);
        var rawCurrency = UnescapeSqlString(match.Groups["currency"].Value);
        var rawPrice = match.Groups["price"].Value;
        var rawDate = UnescapeSqlString(match.Groups["date"].Value);

        if (!Enum.TryParse<ResourceType>(rawType, ignoreCase: true, out var parsedType) || !Enum.IsDefined(parsedType))
        {
            error = $"Tipo de insumo '{rawType}' inválido.";
            return false;
        }

        string validCode;
        try
        {
            validCode = AlphanumericCodeGenerator.ValidateResourceCode(rawCode, parsedType);
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            return false;
        }

        if (!decimal.TryParse(rawPrice, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedPrice)
            || parsedPrice < 0m)
        {
            error = $"Precio unitario '{rawPrice}' inválido para '{validCode}'.";
            return false;
        }

        if (!DateOnly.TryParseExact(rawDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            error = $"Fecha de vigencia '{rawDate}' inválida para '{validCode}' (use YYYY-MM-DD).";
            return false;
        }

        try
        {
            var money = Money.Create(parsedPrice, rawCurrency);
            if (string.IsNullOrWhiteSpace(rawName) || string.IsNullOrWhiteSpace(rawUnit))
            {
                error = $"Nombre y unidad son obligatorios para '{validCode}'.";
                return false;
            }

            command = new ParsedSqlResourceCommand(
                SafeSqlCommandKind.UpsertResource,
                validCode,
                parsedType,
                rawName.Trim(),
                rawUnit.Trim(),
                money.CurrencyCode,
                money.Amount,
                parsedDate);
            return true;
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool TryParseUpdatePriceStatement(
        string statement,
        out ParsedSqlResourceCommand? command,
        out string? error)
    {
        command = null;
        error = null;

        if (!statement.StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var match = UpdatePriceRegex().Match(statement);
        if (!match.Success)
        {
            error = "La sentencia UPDATE permitida es: UPDATE catalog_resources SET unit_price = <decimal>, effective_date = 'YYYY-MM-DD' [, currency_code = 'ARS'] WHERE code = '<CODE>';";
            return false;
        }

        var rawPrice = match.Groups["price"].Value;
        var rawDate = UnescapeSqlString(match.Groups["date"].Value);
        var rawCurrency = match.Groups["currency"].Success
            ? UnescapeSqlString(match.Groups["currency"].Value)
            : null;
        var rawCode = UnescapeSqlString(match.Groups["code"].Value);

        string validCode;
        try
        {
            validCode = AlphanumericCode.Create(rawCode, AlphanumericCodeLevel.Resource).Value;
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            return false;
        }

        if (!decimal.TryParse(rawPrice, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedPrice)
            || parsedPrice < 0m)
        {
            error = $"Precio unitario '{rawPrice}' inválido para '{validCode}'.";
            return false;
        }

        if (!DateOnly.TryParseExact(rawDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            error = $"Fecha de vigencia '{rawDate}' inválida para '{validCode}' (use YYYY-MM-DD).";
            return false;
        }

        string? normalizedCurrency = null;
        if (!string.IsNullOrWhiteSpace(rawCurrency))
        {
            try
            {
                normalizedCurrency = Money.Create(parsedPrice, rawCurrency).CurrencyCode;
            }
            catch (ArgumentException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        command = new ParsedSqlResourceCommand(
            SafeSqlCommandKind.UpdatePrice,
            validCode,
            Type: null,
            Name: null,
            Unit: null,
            CurrencyCode: normalizedCurrency,
            UnitPrice: MoneyRounding.RoundAmount(parsedPrice),
            EffectiveDate: parsedDate);
        return true;
    }

    private static bool TryParseUpdateItemLaborStatement(
        string statement,
        out ParsedSqlItemLaborCommand? command,
        out string? error)
    {
        command = null;
        error = null;

        if (!statement.StartsWith("UPDATE catalog_items", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var match = UpdateItemLaborScopedRegex().Match(statement);
        if (!match.Success)
        {
            match = UpdateItemLaborSimpleRegex().Match(statement);
        }

        if (!match.Success)
        {
            error = "La sentencia UPDATE sobre catalog_items debe respetar exactamente las columnas permitidas de condicionantes de mano de obra.";
            return false;
        }

        var rawSourceRef = match.Groups["srcRef"].Success
            ? UnescapeSqlString(match.Groups["srcRef"].Value)
            : null;
        var rawTrade = UnescapeSqlString(match.Groups["trade"].Value);
        var rawCrew = UnescapeSqlString(match.Groups["crew"].Value);
        var rawStdHours = match.Groups["stdHours"].Value;
        var rawCondFactor = match.Groups["condFactor"].Value;
        var rawCondNotes = UnescapeSqlString(match.Groups["condNotes"].Value);
        var rawEquipNotes = UnescapeSqlString(match.Groups["equipNotes"].Value);
        var rawTemplate = match.Groups["template"].Success
            ? UnescapeSqlString(match.Groups["template"].Value).Trim().ToUpperInvariant()
            : null;
        var rawItemCode = UnescapeSqlString(match.Groups["code"].Value);

        string validItemCode;
        try
        {
            validItemCode = AlphanumericCode.Create(rawItemCode, AlphanumericCodeLevel.Item).Value;
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            return false;
        }

        if (!decimal.TryParse(rawStdHours, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedHours)
            || !decimal.TryParse(rawCondFactor, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedFactor))
        {
            error = $"Valores numéricos de mano de obra inválidos para el ítem '{validItemCode}'.";
            return false;
        }

        try
        {
            var normalizedSourceRef = CatalogItem.NormalizeSourceReferenceCode(rawSourceRef);
            var normalizedTrade = LaborTradeCatalog.NormalizeRequired(rawTrade, "labor_trade");
            var (validatedHours, validatedFactor) = CatalogItem.ValidateLaborMetrics(parsedHours, parsedFactor);

            command = new ParsedSqlItemLaborCommand(
                SafeSqlCommandKind.UpdateItemLaborConditioning,
                rawTemplate,
                validItemCode,
                normalizedSourceRef,
                normalizedTrade,
                rawCrew.Trim(),
                validatedHours,
                validatedFactor,
                rawCondNotes.Trim(),
                rawEquipNotes.Trim());
            return true;
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string UnescapeSqlString(string value) =>
        value.Replace("''", "'", StringComparison.Ordinal);

    [GeneratedRegex(
        @"\b(DROP|DELETE|TRUNCATE|ALTER|CREATE|GRANT|REVOKE|EXECUTE|EXEC|COPY|UNION|MERGE|ATTACH|DETACH|PRAGMA|VACUUM|DO\s+\$\$|pg_)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ForbiddenSqlKeywordsRegex();

    [GeneratedRegex(
        @"^INSERT\s+INTO\s+catalog_resources\s*\(\s*code\s*,\s*type\s*,\s*name\s*,\s*unit\s*,\s*currency_code\s*,\s*unit_price\s*,\s*effective_date\s*\)\s*VALUES\s*\(\s*'(?<code>(?:[^']|'')+)'\s*,\s*'(?<type>(?:[^']|'')+)'\s*,\s*'(?<name>(?:[^']|'')+)'\s*,\s*'(?<unit>(?:[^']|'')+)'\s*,\s*'(?<currency>(?:[^']|'')+)'\s*,\s*(?<price>\d+(?:\.\d{1,4})?)\s*,\s*'(?<date>\d{4}-\d{2}-\d{2})'\s*\)\s*ON\s+CONFLICT\s*\(\s*code\s*\)\s*DO\s+UPDATE\s+SET\s+name\s*=\s*EXCLUDED\.name\s*,\s*unit\s*=\s*EXCLUDED\.unit\s*,\s*currency_code\s*=\s*EXCLUDED\.currency_code\s*,\s*unit_price\s*=\s*EXCLUDED\.unit_price\s*,\s*effective_date\s*=\s*EXCLUDED\.effective_date$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UpsertResourceRegex();

    [GeneratedRegex(
        @"^UPDATE\s+catalog_resources\s+SET\s+unit_price\s*=\s*(?<price>\d+(?:\.\d{1,4})?)\s*,\s*effective_date\s*=\s*'(?<date>\d{4}-\d{2}-\d{2})'(?:\s*,\s*currency_code\s*=\s*'(?<currency>[A-Za-z]{3})')?\s+WHERE\s+code\s*=\s*'(?<code>(?:[^']|'')+)'$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UpdatePriceRegex();

    [GeneratedRegex(
        @"^UPDATE\s+catalog_items\s+SET\s+source_reference_code\s*=\s*(?:NULL|'(?<srcRef>(?:[^']|'')*)')\s*,\s*labor_trade\s*=\s*'(?<trade>(?:[^']|'')+)'\s*,\s*crew_composition\s*=\s*'(?<crew>(?:[^']|'')*)'\s*,\s*standard_labor_hours_per_unit\s*=\s*(?<stdHours>\d+(?:\.\d{1,6})?)\s*,\s*labor_conditioning_factor\s*=\s*(?<condFactor>\d+(?:\.\d{1,6})?)\s*,\s*labor_conditioning_notes\s*=\s*'(?<condNotes>(?:[^']|'')*)'\s*,\s*required_equipment_notes\s*=\s*'(?<equipNotes>(?:[^']|'')*)'\s+FROM\s+catalog_subchapters\s+sc\s+JOIN\s+catalog_chapters\s+ch\s+ON\s+ch\.id\s*=\s*sc\.chapter_id\s+JOIN\s+catalog_templates\s+t\s+ON\s+t\.id\s*=\s*ch\.template_id\s+WHERE\s+catalog_items\.subchapter_id\s*=\s*sc\.id\s+AND\s+t\.code\s*=\s*'(?<template>(?:[^']|'')+)'\s+AND\s+catalog_items\.code\s*=\s*'(?<code>(?:[^']|'')+)'$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UpdateItemLaborScopedRegex();

    [GeneratedRegex(
        @"^UPDATE\s+catalog_items\s+SET\s+source_reference_code\s*=\s*(?:NULL|'(?<srcRef>(?:[^']|'')*)')\s*,\s*labor_trade\s*=\s*'(?<trade>(?:[^']|'')+)'\s*,\s*crew_composition\s*=\s*'(?<crew>(?:[^']|'')*)'\s*,\s*standard_labor_hours_per_unit\s*=\s*(?<stdHours>\d+(?:\.\d{1,6})?)\s*,\s*labor_conditioning_factor\s*=\s*(?<condFactor>\d+(?:\.\d{1,6})?)\s*,\s*labor_conditioning_notes\s*=\s*'(?<condNotes>(?:[^']|'')*)'\s*,\s*required_equipment_notes\s*=\s*'(?<equipNotes>(?:[^']|'')*)'\s+WHERE\s+code\s*=\s*'(?<code>(?:[^']|'')+)'$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UpdateItemLaborSimpleRegex();
}

using System.Globalization;
using System.Text.RegularExpressions;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Common;

public sealed record ParsedExchangeRateSqlRow(
    string BaseCurrency,
    string QuoteCurrency,
    DateOnly EffectiveDate,
    decimal Rate,
    string RateType,
    string? SourceNote);

public sealed record ParsedPriceIndexSqlRow(
    PriceIndexType IndexType,
    int PeriodYear,
    int PeriodMonth,
    decimal IndexValue,
    decimal MonthlyVariationPercent,
    string Source);

public sealed record ParsedEconomicSqlBatch(
    IReadOnlyList<ParsedExchangeRateSqlRow> ExchangeRates,
    IReadOnlyList<ParsedPriceIndexSqlRow> PriceIndices,
    IReadOnlyList<string> Errors);

public static partial class EconomicSqlBatchParser
{
    private static readonly string[] ForbiddenTokens =
    [
        "DROP ",
        "TRUNCATE ",
        "ALTER ",
        "DELETE ",
        "CREATE ",
        "GRANT ",
        "REVOKE ",
        "EXEC ",
        "EXECUTE ",
        "UNION ",
        "COPY ",
        "DO $",
        "PG_SLEEP",
        "INFORMATION_SCHEMA",
        "USERS",
        "TENANTS",
        "REFRESH_TOKENS"
    ];

    [GeneratedRegex(
        @"^INSERT\s+INTO\s+exchange_rates\s*\(\s*base_currency\s*,\s*quote_currency\s*,\s*effective_date\s*,\s*rate\s*,\s*rate_type\s*,\s*source_note\s*\)\s*VALUES\s*\(\s*'(?<base>[A-Za-z]{3})'\s*,\s*'(?<quote>[A-Za-z]{3})'\s*,\s*'(?<date>\d{4}-\d{2}-\d{2})'\s*,\s*(?<rate>\d+(?:\.\d+)?)\s*,\s*'(?<type>[A-Za-z0-9_\- ]{1,32})'\s*,\s*(?:NULL|'(?<note>(?:''|[^'])*)')\s*\)(?:\s+ON\s+CONFLICT\s*\([^)]+\)\s*DO\s+UPDATE\s+SET\s+rate\s*=\s*EXCLUDED\.rate\s*,\s*source_note\s*=\s*EXCLUDED\.source_note)?$",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ExchangeRateInsertRegex();

    [GeneratedRegex(
        @"^INSERT\s+INTO\s+price_index_records\s*\(\s*index_type\s*,\s*period_year\s*,\s*period_month\s*,\s*index_value\s*,\s*monthly_variation_percent\s*,\s*source\s*\)\s*VALUES\s*\(\s*'(?<type>IPC|ICC)'\s*,\s*(?<year>\d{4})\s*,\s*(?<month>\d{1,2})\s*,\s*(?<val>\d+(?:\.\d+)?)\s*,\s*(?<var>-?\d+(?:\.\d+)?)\s*,\s*'(?<source>(?:''|[^'])+)'\s*\)(?:\s+ON\s+CONFLICT\s*\([^)]+\)\s*DO\s+UPDATE\s+SET\s+index_value\s*=\s*EXCLUDED\.index_value\s*,\s*monthly_variation_percent\s*=\s*EXCLUDED\.monthly_variation_percent\s*,\s*source\s*=\s*EXCLUDED\.source)?$",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex PriceIndexInsertRegex();

    public static ParsedEconomicSqlBatch Parse(string sqlScript)
    {
        if (string.IsNullOrWhiteSpace(sqlScript))
        {
            return new ParsedEconomicSqlBatch([], [], ["El script SQL está vacío."]);
        }

        var exchangeRates = new List<ParsedExchangeRateSqlRow>();
        var priceIndices = new List<ParsedPriceIndexSqlRow>();
        var errors = new List<string>();

        var cleanedLines = sqlScript
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n')
            .Where(line => !line.TrimStart().StartsWith("--", StringComparison.Ordinal));

        var statements = string.Join('\n', cleanedLines)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var statementIndex = 0;
        foreach (var rawStatement in statements)
        {
            var statement = rawStatement.Trim();
            if (statement.Length == 0
                || string.Equals(statement, "BEGIN", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statement, "COMMIT", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            statementIndex++;
            var upper = statement.ToUpperInvariant();
            var forbidden = ForbiddenTokens.FirstOrDefault(token => upper.Contains(token, StringComparison.Ordinal));
            if (forbidden is not null)
            {
                errors.Add($"Sentencia #{statementIndex} rechazada: contiene directiva SQL no permitida ('{forbidden.Trim()}').");
                continue;
            }

            var fxMatch = ExchangeRateInsertRegex().Match(statement);
            if (fxMatch.Success)
            {
                if (!DateOnly.TryParseExact(
                        fxMatch.Groups["date"].Value,
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var effectiveDate))
                {
                    errors.Add($"Sentencia #{statementIndex}: fecha inválida '{fxMatch.Groups["date"].Value}'.");
                    continue;
                }

                if (!decimal.TryParse(
                        fxMatch.Groups["rate"].Value,
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var rate) || rate <= 0m)
                {
                    errors.Add($"Sentencia #{statementIndex}: tipo de cambio inválido.");
                    continue;
                }

                var note = fxMatch.Groups["note"].Success
                    ? fxMatch.Groups["note"].Value.Replace("''", "'", StringComparison.Ordinal)
                    : null;

                exchangeRates.Add(new ParsedExchangeRateSqlRow(
                    fxMatch.Groups["base"].Value.ToUpperInvariant(),
                    fxMatch.Groups["quote"].Value.ToUpperInvariant(),
                    effectiveDate,
                    MoneyRounding.RoundRate(rate),
                    fxMatch.Groups["type"].Value.Trim().ToUpperInvariant(),
                    note));
                continue;
            }

            var idxMatch = PriceIndexInsertRegex().Match(statement);
            if (idxMatch.Success)
            {
                var year = int.Parse(idxMatch.Groups["year"].Value, CultureInfo.InvariantCulture);
                var month = int.Parse(idxMatch.Groups["month"].Value, CultureInfo.InvariantCulture);
                var indexValue = decimal.Parse(idxMatch.Groups["val"].Value, NumberStyles.Number, CultureInfo.InvariantCulture);
                var variation = decimal.Parse(idxMatch.Groups["var"].Value, NumberStyles.Number, CultureInfo.InvariantCulture);
                var source = idxMatch.Groups["source"].Value.Replace("''", "'", StringComparison.Ordinal).Trim();

                if (year < 1990 || year > 2100 || month < 1 || month > 12 || indexValue <= 0m || string.IsNullOrWhiteSpace(source))
                {
                    errors.Add($"Sentencia #{statementIndex}: valores de índice IPC/ICC fuera de rango.");
                    continue;
                }

                priceIndices.Add(new ParsedPriceIndexSqlRow(
                    PriceIndexRecord.ParseIndexType(idxMatch.Groups["type"].Value),
                    year,
                    month,
                    MoneyRounding.RoundRate(indexValue),
                    MoneyRounding.RoundPercentage(variation),
                    source));
                continue;
            }

            errors.Add($"Sentencia #{statementIndex} rechazada: solo se admiten sentencias parametrizadas INSERT INTO exchange_rates o price_index_records.");
        }

        if (statementIndex == 0 && errors.Count == 0)
        {
            errors.Add("El script SQL no contiene sentencias válidas para tipos de cambio ni índices.");
        }

        return new ParsedEconomicSqlBatch(exchangeRates, priceIndices, errors);
    }
}

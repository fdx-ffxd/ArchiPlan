using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Seeding;

public sealed class EconomicDataSeeder(ArchBudgetDbContext dbContext)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        var hasChanges = false;

        var existingGlobalRates = await dbContext.ExchangeRates
            .IgnoreQueryFilters()
            .Where(x => x.TenantId == null)
            .Select(x => new { x.BaseCurrency, x.QuoteCurrency, x.EffectiveDate, x.RateType })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var rateSeeds = new (string Base, string Quote, DateOnly Date, decimal Rate, string Type, string Note)[]
        {
            ("ARS", "USD", new DateOnly(2026, 10, 1), 1085.000000m, "OFICIAL", "BNA Tipo Vendedor referencia octubre 2026"),
            ("ARS", "USD", new DateOnly(2026, 10, 1), 1165.000000m, "MEP", "Cotización MEP cierre octubre 2026"),
            ("ARS", "USD", new DateOnly(2026, 11, 1), 1105.000000m, "OFICIAL", "BNA Tipo Vendedor referencia noviembre 2026"),
            ("ARS", "USD", new DateOnly(2026, 11, 1), 1185.000000m, "MEP", "Cotización MEP cierre noviembre 2026"),
            ("ARS", "USD", new DateOnly(2026, 12, 1), 1125.000000m, "OFICIAL", "BNA Tipo Vendedor referencia diciembre 2026"),
            ("ARS", "USD", new DateOnly(2026, 12, 1), 1200.000000m, "MEP", "Cotización MEP referencia diciembre 2026"),
            ("ARS", "USD", new DateOnly(2026, 12, 1), 1190.000000m, "CONVENIO", "Tipo de cambio contractual de estudio diciembre 2026")
        };

        foreach (var seed in rateSeeds)
        {
            var exists = existingGlobalRates.Any(x =>
                x.BaseCurrency == seed.Base
                && x.QuoteCurrency == seed.Quote
                && x.EffectiveDate == seed.Date
                && x.RateType == seed.Type);

            if (!exists)
            {
                await dbContext.ExchangeRates.AddAsync(
                    ExchangeRate.Create(null, seed.Base, seed.Quote, seed.Date, seed.Rate, seed.Type, seed.Note, nowUtc),
                    cancellationToken).ConfigureAwait(false);
                hasChanges = true;
            }
        }

        var existingGlobalIndices = await dbContext.PriceIndexRecords
            .IgnoreQueryFilters()
            .Where(x => x.TenantId == null)
            .Select(x => new { x.IndexType, x.PeriodYear, x.PeriodMonth })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var indexSeeds = new (PriceIndexType Type, int Year, int Month, decimal Value, decimal MonthlyVar, string Source)[]
        {
            (PriceIndexType.IPC, 2026, 7, 100.000000m, 2.1000m, "INDEC Nivel General"),
            (PriceIndexType.IPC, 2026, 8, 102.400000m, 2.4000m, "INDEC Nivel General"),
            (PriceIndexType.IPC, 2026, 9, 104.652800m, 2.2000m, "INDEC Nivel General"),
            (PriceIndexType.IPC, 2026, 10, 107.059814m, 2.3000m, "INDEC Nivel General"),
            (PriceIndexType.IPC, 2026, 11, 109.201010m, 2.0000m, "INDEC Nivel General"),
            (PriceIndexType.IPC, 2026, 12, 111.494231m, 2.1000m, "INDEC Nivel General"),
            (PriceIndexType.ICC, 2026, 7, 100.000000m, 2.5000m, "CAC / INDEC Costo Construcción"),
            (PriceIndexType.ICC, 2026, 8, 103.000000m, 3.0000m, "CAC / INDEC Costo Construcción"),
            (PriceIndexType.ICC, 2026, 9, 105.884000m, 2.8000m, "CAC / INDEC Costo Construcción"),
            (PriceIndexType.ICC, 2026, 10, 108.531100m, 2.5000m, "CAC / INDEC Costo Construcción"),
            (PriceIndexType.ICC, 2026, 11, 111.352909m, 2.6000m, "CAC / INDEC Costo Construcción"),
            (PriceIndexType.ICC, 2026, 12, 114.693496m, 3.0000m, "CAC / INDEC Costo Construcción")
        };

        foreach (var seed in indexSeeds)
        {
            var exists = existingGlobalIndices.Any(x =>
                x.IndexType == seed.Type
                && x.PeriodYear == seed.Year
                && x.PeriodMonth == seed.Month);

            if (!exists)
            {
                await dbContext.PriceIndexRecords.AddAsync(
                    PriceIndexRecord.Create(null, seed.Type, seed.Year, seed.Month, seed.Value, seed.MonthlyVar, seed.Source, nowUtc),
                    cancellationToken).ConfigureAwait(false);
                hasChanges = true;
            }
        }

        if (hasChanges)
        {
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}

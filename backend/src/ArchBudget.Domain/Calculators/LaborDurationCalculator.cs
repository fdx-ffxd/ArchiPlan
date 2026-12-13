using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Calculators;

public sealed record LaborDurationInput(
    decimal Quantity,
    decimal OfficialHoursPerUnit,
    decimal HelperHoursPerUnit,
    decimal LaborConditioningFactor,
    int AssignedOfficials,
    int AssignedHelpers,
    decimal WorkdayHours,
    int DefaultOfficials,
    int DefaultHelpers,
    int RecommendedMaxCrews);

public sealed record LaborDurationResult(
    decimal EffectiveOfficialHoursPerUnit,
    decimal EffectiveHelperHoursPerUnit,
    decimal OfficialDurationDays,
    decimal HelperDurationDays,
    decimal RawDurationDays,
    int ScheduledDurationDays,
    decimal RoundingRemainderDays,
    bool IsOverSaturated,
    bool IsCrewImbalanced,
    decimal ImbalanceIdleRatio,
    decimal EffectiveBilledOfficialHoursPerUnit,
    decimal EffectiveBilledHelperHoursPerUnit);

public static class LaborDurationCalculator
{
    public const decimal CrewImbalanceIdleThreshold = 0.350000m;

    public static LaborDurationResult Calculate(LaborDurationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (input.Quantity < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(input), input.Quantity, "La cantidad de cómputo no puede ser negativa.");
        }

        if (input.OfficialHoursPerUnit < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(input), input.OfficialHoursPerUnit, "Las horas de oficial por unidad no pueden ser negativas.");
        }

        if (input.HelperHoursPerUnit < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(input), input.HelperHoursPerUnit, "Las horas de ayudante por unidad no pueden ser negativas.");
        }

        if (input.LaborConditioningFactor < Entities.CatalogItem.MinLaborConditioningFactor)
        {
            throw new ArgumentOutOfRangeException(
                nameof(input),
                input.LaborConditioningFactor,
                $"El factor de condicionamiento debe ser mayor o igual a {Entities.CatalogItem.MinLaborConditioningFactor:F6}.");
        }

        if (input.AssignedOfficials < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(input), input.AssignedOfficials, "Los oficiales asignados no pueden ser negativos.");
        }

        if (input.AssignedHelpers < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(input), input.AssignedHelpers, "Los ayudantes asignados no pueden ser negativos.");
        }

        if (input.WorkdayHours <= 0m || input.WorkdayHours > 24m)
        {
            throw new ArgumentOutOfRangeException(nameof(input), input.WorkdayHours, "Las horas laborables por jornada deben estar entre 0 y 24.");
        }

        var hOfEff = MoneyRounding.RoundRate(input.OfficialHoursPerUnit * input.LaborConditioningFactor);
        var hAyEff = MoneyRounding.RoundRate(input.HelperHoursPerUnit * input.LaborConditioningFactor);

        if (hOfEff > 0m && input.AssignedOfficials < 1)
        {
            throw new ArgumentException(
                "El ítem requiere horas de Oficial (OfficialHoursPerUnit > 0), por lo que debe asignar al menos 1 Oficial.",
                nameof(input));
        }

        if (hAyEff > 0m && input.AssignedHelpers < 1)
        {
            throw new ArgumentException(
                "El ítem requiere horas de Ayudante (HelperHoursPerUnit > 0), por lo que debe asignar al menos 1 Ayudante.",
                nameof(input));
        }

        var dOf = (input.Quantity > 0m && hOfEff > 0m)
            ? MoneyRounding.RoundRate((input.Quantity * hOfEff) / (input.AssignedOfficials * input.WorkdayHours))
            : 0.000000m;

        var dAy = (input.Quantity > 0m && hAyEff > 0m)
            ? MoneyRounding.RoundRate((input.Quantity * hAyEff) / (input.AssignedHelpers * input.WorkdayHours))
            : 0.000000m;

        var rawDurationDays = Math.Max(dOf, dAy);
        var scheduledDurationDays = (input.Quantity == 0m || rawDurationDays == 0m)
            ? 0
            : (int)Math.Ceiling(rawDurationDays);
        var roundingRemainderDays = MoneyRounding.RoundRate(scheduledDurationDays - rawDurationDays);

        var isOverSaturated = input.RecommendedMaxCrews > 0
            && ((input.DefaultOfficials > 0 && input.AssignedOfficials > input.DefaultOfficials * input.RecommendedMaxCrews)
                || (input.DefaultHelpers > 0 && input.AssignedHelpers > input.DefaultHelpers * input.RecommendedMaxCrews));

        var imbalanceIdleRatio = 0.000000m;
        if (dOf > 0m && dAy > 0m && rawDurationDays > 0m)
        {
            var fasterRoleDays = Math.Min(dOf, dAy);
            imbalanceIdleRatio = MoneyRounding.RoundRate((rawDurationDays - fasterRoleDays) / rawDurationDays);
        }
        else if ((dOf > 0m && dAy == 0m && input.AssignedHelpers > 0)
            || (dAy > 0m && dOf == 0m && input.AssignedOfficials > 0))
        {
            imbalanceIdleRatio = 1.000000m;
        }

        var isCrewImbalanced = imbalanceIdleRatio > CrewImbalanceIdleThreshold;

        var billedOfficialHoursPerUnit = input.Quantity > 0m
            ? MoneyRounding.RoundRate((scheduledDurationDays * input.AssignedOfficials * input.WorkdayHours) / input.Quantity)
            : hOfEff;

        var billedHelperHoursPerUnit = input.Quantity > 0m
            ? MoneyRounding.RoundRate((scheduledDurationDays * input.AssignedHelpers * input.WorkdayHours) / input.Quantity)
            : hAyEff;

        return new LaborDurationResult(
            hOfEff,
            hAyEff,
            dOf,
            dAy,
            rawDurationDays,
            scheduledDurationDays,
            roundingRemainderDays,
            isOverSaturated,
            isCrewImbalanced,
            imbalanceIdleRatio,
            billedOfficialHoursPerUnit,
            billedHelperHoursPerUnit);
    }
}

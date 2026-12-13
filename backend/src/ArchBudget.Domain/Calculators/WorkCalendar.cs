namespace ArchBudget.Domain.Calculators;

public sealed class WorkCalendar
{
    private readonly HashSet<DateOnly> _holidays;

    public DateOnly ProjectStartDate { get; }
    public DateOnly EffectiveStartDate { get; }
    public bool IncludeSaturdays { get; }
    public IReadOnlySet<DateOnly> Holidays => _holidays;

    public WorkCalendar(
        DateOnly projectStartDate,
        bool includeSaturdays = false,
        IEnumerable<DateOnly>? holidays = null)
    {
        if (projectStartDate == default)
        {
            throw new ArgumentException("La fecha de inicio del proyecto es obligatoria.", nameof(projectStartDate));
        }

        ProjectStartDate = projectStartDate;
        IncludeSaturdays = includeSaturdays;
        _holidays = holidays is null ? [] : [.. holidays];
        EffectiveStartDate = GetNextOrSameWorkDay(projectStartDate);
    }

    public bool IsWorkDay(DateOnly date)
    {
        if (date.DayOfWeek == DayOfWeek.Sunday)
        {
            return false;
        }

        if (!IncludeSaturdays && date.DayOfWeek == DayOfWeek.Saturday)
        {
            return false;
        }

        return !_holidays.Contains(date);
    }

    public DateOnly GetNextOrSameWorkDay(DateOnly date)
    {
        var cursor = date;
        var guard = 0;
        while (!IsWorkDay(cursor))
        {
            cursor = cursor.AddDays(1);
            guard++;
            if (guard > 3660)
            {
                throw new InvalidOperationException("No se encontró un día hábil válido dentro de los próximos 10 años.");
            }
        }

        return cursor;
    }

    public DateOnly GetDateForWorkDayIndex(int workDayIndex)
    {
        var cursor = EffectiveStartDate;
        if (workDayIndex == 0)
        {
            return cursor;
        }

        if (workDayIndex > 0)
        {
            var remaining = workDayIndex;
            while (remaining > 0)
            {
                cursor = cursor.AddDays(1);
                if (IsWorkDay(cursor))
                {
                    remaining--;
                }
            }

            return cursor;
        }

        var backward = -workDayIndex;
        while (backward > 0)
        {
            cursor = cursor.AddDays(-1);
            if (IsWorkDay(cursor))
            {
                backward--;
            }
        }

        return cursor;
    }

    public int GetWorkDayIndex(DateOnly date)
    {
        var target = GetNextOrSameWorkDay(date);
        if (target == EffectiveStartDate)
        {
            return 0;
        }

        var index = 0;
        var cursor = EffectiveStartDate;
        if (target > EffectiveStartDate)
        {
            while (cursor < target)
            {
                cursor = cursor.AddDays(1);
                if (IsWorkDay(cursor))
                {
                    index++;
                }
            }

            return index;
        }

        while (cursor > target)
        {
            cursor = cursor.AddDays(-1);
            if (IsWorkDay(cursor))
            {
                index--;
            }
        }

        return index;
    }

    public (DateOnly StartDate, DateOnly EndDate) GetTaskCalendarDates(int startWorkDayIndex, int scheduledDurationDays)
    {
        if (scheduledDurationDays < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scheduledDurationDays), scheduledDurationDays, "La duración programada no puede ser negativa.");
        }

        var startDate = GetDateForWorkDayIndex(startWorkDayIndex);
        if (scheduledDurationDays <= 1)
        {
            return (startDate, startDate);
        }

        var endDate = GetDateForWorkDayIndex(startWorkDayIndex + scheduledDurationDays - 1);
        return (startDate, endDate);
    }

    public IReadOnlyList<DateOnly> EnumerateWorkDates(int startWorkDayIndex, int scheduledDurationDays)
    {
        if (scheduledDurationDays <= 0)
        {
            return [];
        }

        var dates = new List<DateOnly>(scheduledDurationDays);
        var cursor = GetDateForWorkDayIndex(startWorkDayIndex);
        dates.Add(cursor);

        while (dates.Count < scheduledDurationDays)
        {
            cursor = cursor.AddDays(1);
            if (IsWorkDay(cursor))
            {
                dates.Add(cursor);
            }
        }

        return dates;
    }

    public IReadOnlyList<DateOnly> EnumerateWorkDatesInRange(DateOnly startDate, DateOnly endDate)
    {
        if (endDate < startDate)
        {
            return [];
        }

        var dates = new List<DateOnly>();
        for (var cursor = startDate; cursor <= endDate; cursor = cursor.AddDays(1))
        {
            if (IsWorkDay(cursor))
            {
                dates.Add(cursor);
            }
        }

        return dates;
    }
}

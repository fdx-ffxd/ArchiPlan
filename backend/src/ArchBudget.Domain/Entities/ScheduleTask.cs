using System.Globalization;
using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class ScheduleTask : ITenantScopedEntity
{
    private readonly List<ScheduleTaskDependency> _dependencies = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid BudgetVersionId { get; private set; }
    public Guid? ProjectChapterId { get; private set; }
    public Guid? ProjectSubChapterId { get; private set; }
    public Guid? ProjectItemId { get; private set; }
    public ScheduleTaskLevel TaskLevel { get; private set; } = ScheduleTaskLevel.Item;
    public Guid? ParentSummaryTaskId { get; private set; }
    public ScheduleTask? ParentSummaryTask { get; private set; }
    public string TaskCode { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public int DurationDays { get; private set; }
    public int AssignedOfficials { get; private set; }
    public int AssignedHelpers { get; private set; }
    public decimal RawDurationDays { get; private set; }
    public int ScheduledDurationDays { get; private set; }
    public decimal RoundingRemainderDays { get; private set; }
    public int EarlyStartWorkDay { get; private set; }
    public int EarlyFinishWorkDay { get; private set; }
    public int LateStartWorkDay { get; private set; }
    public int LateFinishWorkDay { get; private set; }
    public int TotalFloatDays { get; private set; }
    public int FreeFloatDays { get; private set; }
    public bool IsCritical { get; private set; }
    public bool IsManualDateOverride { get; private set; }
    public decimal ProgressPercent { get; private set; }
    public int SortOrder { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<ScheduleTaskDependency> Dependencies => _dependencies;

    private ScheduleTask()
    {
    }

    public static ScheduleTask Create(
        Guid tenantId,
        Guid projectId,
        Guid budgetVersionId,
        string taskCode,
        string name,
        DateOnly startDate,
        DateOnly endDate,
        decimal progressPercent,
        Guid? projectChapterId,
        Guid? projectSubChapterId,
        Guid? projectItemId,
        int sortOrder,
        DateTimeOffset createdAtUtc,
        ScheduleTaskLevel taskLevel = ScheduleTaskLevel.Item,
        Guid? parentSummaryTaskId = null,
        int assignedOfficials = 0,
        int assignedHelpers = 0,
        bool isManualDateOverride = false)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("El proyecto es obligatorio.", nameof(projectId));
        }

        if (budgetVersionId == Guid.Empty)
        {
            throw new ArgumentException("La versión de presupuesto es obligatoria.", nameof(budgetVersionId));
        }

        var normalizedCode = ValidateCode(taskCode);
        var normalizedName = ValidateName(name);
        var duration = ValidateAndCalculateDuration(startDate, endDate);
        ValidateProgress(progressPercent);
        ValidateSingleBudgetLink(projectChapterId, projectSubChapterId, projectItemId);
        ValidateCrewCounts(assignedOfficials, assignedHelpers);

        var id = Guid.NewGuid();
        if (parentSummaryTaskId == id)
        {
            throw new ArgumentException("Una tarea no puede ser resumen padre de sí misma.", nameof(parentSummaryTaskId));
        }

        return new ScheduleTask
        {
            Id = id,
            TenantId = tenantId,
            ProjectId = projectId,
            BudgetVersionId = budgetVersionId,
            ProjectChapterId = projectChapterId,
            ProjectSubChapterId = projectSubChapterId,
            ProjectItemId = projectItemId,
            TaskLevel = taskLevel,
            ParentSummaryTaskId = parentSummaryTaskId,
            TaskCode = normalizedCode,
            Name = normalizedName,
            StartDate = startDate,
            EndDate = endDate,
            DurationDays = duration,
            AssignedOfficials = assignedOfficials,
            AssignedHelpers = assignedHelpers,
            RawDurationDays = MoneyRounding.RoundRate(duration),
            ScheduledDurationDays = duration,
            RoundingRemainderDays = 0.000000m,
            EarlyStartWorkDay = 0,
            EarlyFinishWorkDay = duration,
            LateStartWorkDay = 0,
            LateFinishWorkDay = duration,
            TotalFloatDays = 0,
            FreeFloatDays = 0,
            IsCritical = false,
            IsManualDateOverride = isManualDateOverride,
            ProgressPercent = MoneyRounding.RoundPercentage(progressPercent),
            SortOrder = sortOrder > 0 ? sortOrder : 1,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void Update(
        string name,
        DateOnly startDate,
        DateOnly endDate,
        decimal progressPercent,
        Guid? projectChapterId,
        Guid? projectSubChapterId,
        Guid? projectItemId,
        int sortOrder,
        DateTimeOffset updatedAtUtc,
        ScheduleTaskLevel? taskLevel = null,
        Guid? parentSummaryTaskId = null,
        bool updateParentSummaryTaskId = false,
        int? assignedOfficials = null,
        int? assignedHelpers = null,
        bool? isManualDateOverride = null)
    {
        var normalizedName = ValidateName(name);
        var duration = ValidateAndCalculateDuration(startDate, endDate);
        ValidateProgress(progressPercent);
        ValidateSingleBudgetLink(projectChapterId, projectSubChapterId, projectItemId);

        var resolvedOfficials = assignedOfficials ?? AssignedOfficials;
        var resolvedHelpers = assignedHelpers ?? AssignedHelpers;
        ValidateCrewCounts(resolvedOfficials, resolvedHelpers);

        if (updateParentSummaryTaskId)
        {
            if (parentSummaryTaskId == Id)
            {
                throw new ArgumentException("Una tarea no puede ser resumen padre de sí misma.", nameof(parentSummaryTaskId));
            }

            ParentSummaryTaskId = parentSummaryTaskId;
        }

        if (taskLevel.HasValue)
        {
            TaskLevel = taskLevel.Value;
        }

        Name = normalizedName;
        StartDate = startDate;
        EndDate = endDate;
        DurationDays = duration;
        AssignedOfficials = resolvedOfficials;
        AssignedHelpers = resolvedHelpers;
        if (isManualDateOverride.HasValue)
        {
            IsManualDateOverride = isManualDateOverride.Value;
        }

        ProgressPercent = MoneyRounding.RoundPercentage(progressPercent);
        ProjectChapterId = projectChapterId;
        ProjectSubChapterId = projectSubChapterId;
        ProjectItemId = projectItemId;
        SortOrder = sortOrder > 0 ? sortOrder : SortOrder;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void AssignCrew(int assignedOfficials, int assignedHelpers, DateTimeOffset updatedAtUtc)
    {
        ValidateCrewCounts(assignedOfficials, assignedHelpers);
        AssignedOfficials = assignedOfficials;
        AssignedHelpers = assignedHelpers;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void ApplyDurationCalculation(
        decimal rawDurationDays,
        int scheduledDurationDays,
        decimal roundingRemainderDays,
        DateTimeOffset updatedAtUtc)
    {
        if (rawDurationDays < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(rawDurationDays), rawDurationDays, "La duración bruta no puede ser negativa.");
        }

        if (scheduledDurationDays < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scheduledDurationDays), scheduledDurationDays, "La duración programada no puede ser negativa.");
        }

        if (roundingRemainderDays < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(roundingRemainderDays), roundingRemainderDays, "El remanente de redondeo no puede ser negativo.");
        }

        RawDurationDays = MoneyRounding.RoundRate(rawDurationDays);
        ScheduledDurationDays = scheduledDurationDays;
        RoundingRemainderDays = MoneyRounding.RoundRate(roundingRemainderDays);
        UpdatedAtUtc = updatedAtUtc;
    }

    public void ApplyCpmSchedule(
        DateOnly startDate,
        DateOnly endDate,
        int earlyStartWorkDay,
        int earlyFinishWorkDay,
        int lateStartWorkDay,
        int lateFinishWorkDay,
        int totalFloatDays,
        int freeFloatDays,
        bool isCritical,
        DateTimeOffset updatedAtUtc)
    {
        var calendarDuration = ValidateAndCalculateDuration(startDate, endDate);
        StartDate = startDate;
        EndDate = endDate;
        DurationDays = calendarDuration;
        EarlyStartWorkDay = earlyStartWorkDay;
        EarlyFinishWorkDay = earlyFinishWorkDay;
        LateStartWorkDay = lateStartWorkDay;
        LateFinishWorkDay = lateFinishWorkDay;
        TotalFloatDays = totalFloatDays;
        FreeFloatDays = freeFloatDays;
        IsCritical = isCritical;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void ApplySummaryRollup(
        DateOnly startDate,
        DateOnly endDate,
        decimal rawDurationDays,
        int scheduledDurationDays,
        decimal roundingRemainderDays,
        int earlyStartWorkDay,
        int earlyFinishWorkDay,
        int lateStartWorkDay,
        int lateFinishWorkDay,
        int totalFloatDays,
        int freeFloatDays,
        bool isCritical,
        DateTimeOffset updatedAtUtc)
    {
        var calendarDuration = ValidateAndCalculateDuration(startDate, endDate);
        StartDate = startDate;
        EndDate = endDate;
        DurationDays = calendarDuration;
        RawDurationDays = MoneyRounding.RoundRate(rawDurationDays);
        ScheduledDurationDays = scheduledDurationDays;
        RoundingRemainderDays = MoneyRounding.RoundRate(roundingRemainderDays);
        EarlyStartWorkDay = earlyStartWorkDay;
        EarlyFinishWorkDay = earlyFinishWorkDay;
        LateStartWorkDay = lateStartWorkDay;
        LateFinishWorkDay = lateFinishWorkDay;
        TotalFloatDays = totalFloatDays;
        FreeFloatDays = freeFloatDays;
        IsCritical = isCritical;
        UpdatedAtUtc = updatedAtUtc;
    }

    public static string NextCode(IEnumerable<string> existingCodes)
    {
        ArgumentNullException.ThrowIfNull(existingCodes);
        var set = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i <= 999; i++)
        {
            var candidate = string.Create(CultureInfo.InvariantCulture, $"T{i:D2}");
            if (!set.Contains(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Se alcanzó el límite máximo de tareas en el cronograma.");
    }

    private static string ValidateCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("El código de tarea es obligatorio.", nameof(code));
        }

        var trimmed = code.Trim().ToUpperInvariant();
        if (trimmed.Length > 24)
        {
            throw new ArgumentException("El código de tarea no puede superar los 24 caracteres.", nameof(code));
        }

        return trimmed;
    }

    private static string ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre de la tarea es obligatorio.", nameof(name));
        }

        var trimmed = name.Trim();
        if (trimmed.Length > 200)
        {
            throw new ArgumentException("El nombre de la tarea no puede superar los 200 caracteres.", nameof(name));
        }

        return trimmed;
    }

    private static int ValidateAndCalculateDuration(DateOnly startDate, DateOnly endDate)
    {
        if (startDate == default || endDate == default)
        {
            throw new ArgumentException("Las fechas de inicio y fin de la tarea son obligatorias.");
        }

        if (endDate < startDate)
        {
            throw new ArgumentException("La fecha de fin no puede ser anterior a la fecha de inicio.");
        }

        return (endDate.DayNumber - startDate.DayNumber) + 1;
    }

    private static void ValidateProgress(decimal progressPercent)
    {
        if (progressPercent < 0m || progressPercent > 100m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(progressPercent),
                progressPercent,
                "El porcentaje de avance debe estar entre 0 y 100.");
        }
    }

    private static void ValidateCrewCounts(int assignedOfficials, int assignedHelpers)
    {
        if (assignedOfficials < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(assignedOfficials),
                assignedOfficials,
                "La cantidad de oficiales asignados no puede ser negativa.");
        }

        if (assignedHelpers < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(assignedHelpers),
                assignedHelpers,
                "La cantidad de ayudantes asignados no puede ser negativa.");
        }
    }

    private static void ValidateSingleBudgetLink(Guid? chapterId, Guid? subChapterId, Guid? itemId)
    {
        var count = (chapterId.HasValue ? 1 : 0)
            + (subChapterId.HasValue ? 1 : 0)
            + (itemId.HasValue ? 1 : 0);

        if (count > 1)
        {
            throw new ArgumentException(
                "Una tarea solo puede vincularse a un único nivel del presupuesto (Rubro, Subrubro o Ítem).");
        }
    }
}

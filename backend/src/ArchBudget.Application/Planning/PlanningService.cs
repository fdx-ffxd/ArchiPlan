using ArchBudget.Application.Certificates;
using ArchBudget.Application.Common;
using ArchBudget.Application.Economics;
using ArchBudget.Application.Execution;
using ArchBudget.Application.Projects;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Planning;

public sealed class PlanningService
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IProjectRepository _projectRepository;
    private readonly ICertificateRepository _certificateRepository;
    private readonly IActualExpenseRepository _actualExpenseRepository;
    private readonly IEconomicsRepository _economicsRepository;
    private readonly ITenantContext _tenantContext;

    public PlanningService(
        IScheduleRepository scheduleRepository,
        IProjectRepository projectRepository,
        ICertificateRepository certificateRepository,
        IActualExpenseRepository actualExpenseRepository,
        IEconomicsRepository economicsRepository,
        ITenantContext tenantContext)
    {
        _scheduleRepository = scheduleRepository;
        _projectRepository = projectRepository;
        _certificateRepository = certificateRepository;
        _actualExpenseRepository = actualExpenseRepository;
        _economicsRepository = economicsRepository;
        _tenantContext = tenantContext;
    }

    public async Task<OperationResult<GanttChartDto>> GetGanttAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        return await GetGanttFromVersionAsync(version, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<OperationResult<GanttChartDto>> GetGanttFromVersionAsync(
        BudgetVersion version,
        CancellationToken cancellationToken)
    {
        var projectId = version.ProjectId;
        var versionId = version.Id;

        var tasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        var dependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success(BuildGanttDto(version, tasks, dependencies, holidays, certificates, 0m, 0m, 0));
    }

    public async Task<OperationResult<GanttChartDto>> UpdateWorkCalendarAsync(
        Guid projectId,
        Guid versionId,
        UpdateWorkCalendarRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        if (!version.IsMutable)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} está {version.Status.ToString().ToUpperInvariant()} y no permite modificar el calendario de obra ni los costos de mano de obra.");
        }

        var tenantId = version.TenantId ?? _tenantContext.TenantId;
        if (!tenantId.HasValue)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Forbidden,
                "No se pudo determinar el estudio (Tenant) para actualizar el calendario.");
        }

        var now = DateTimeOffset.UtcNow;
        var workdayHours = request.WorkdayHours > 0m ? request.WorkdayHours : version.WorkdayHours;
        try
        {
            version.UpdateWorkCalendar(workdayHours, request.IncludeSaturdays, request.ProjectStartDate, now);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
        }

        var tasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var dependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var existingHolidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        List<ProjectWorkHoliday> effectiveHolidays = [.. existingHolidays];
        List<ProjectWorkHoliday>? replacementHolidays = null;

        if (request.Holidays is not null)
        {
            var seenDates = new HashSet<DateOnly>();
            replacementHolidays = new List<ProjectWorkHoliday>(request.Holidays.Count);
            try
            {
                foreach (var item in request.Holidays)
                {
                    if (!seenDates.Add(item.HolidayDate))
                    {
                        return OperationResult.Failure<GanttChartDto>(
                            OperationErrorKind.Validation,
                            $"Fecha de feriado duplicada: {item.HolidayDate:yyyy-MM-dd}.");
                    }

                    replacementHolidays.Add(ProjectWorkHoliday.Create(
                        tenantId.Value,
                        projectId,
                        item.HolidayDate,
                        item.Description));
                }
            }
            catch (ArgumentException ex)
            {
                return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
            }

            effectiveHolidays = replacementHolidays;
        }

        var beforeWorkingDays = tasks.Count > 0 ? tasks.Max(t => t.EarlyFinishWorkDay) : 0;
        decimal laborDeltaBase = 0m;
        decimal laborDeltaSec = 0m;
        var afterWorkingDays = beforeWorkingDays;

        try
        {
            await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
            {
                if (replacementHolidays is not null)
                {
                    if (existingHolidays.Count > 0)
                    {
                        _scheduleRepository.RemoveHolidays(existingHolidays);
                    }

                    if (replacementHolidays.Count > 0)
                    {
                        await _scheduleRepository.AddHolidaysAsync(replacementHolidays, ct).ConfigureAwait(false);
                    }
                }

                var sync = RecalculateScheduleAndSyncLaborApu(
                    version,
                    tasks,
                    dependencies,
                    effectiveHolidays,
                    syncLaborApu: true,
                    now);

                laborDeltaBase = sync.LaborCostDeltaBase;
                laborDeltaSec = sync.LaborCostDeltaSecondary;
                afterWorkingDays = sync.ProjectDurationWorkDays;

                await _scheduleRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        tenantId,
                        _tenantContext.UserId,
                        _tenantContext.UserEmail,
                        "SCHEDULE_CALENDAR_UPDATED",
                        nameof(BudgetVersion),
                        version.Id.ToString(),
                        $"Calendario actualizado en {version.VersionCode}: {version.WorkdayHours:F2}h/día, sábados={(version.IncludeSaturdays ? "SÍ" : "NO")}, feriados={effectiveHolidays.Count}, delta MO={laborDeltaBase:F2} {version.BaseCurrencyCode}.",
                        now),
                    ct).ConfigureAwait(false);

                await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
        }

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success(
            BuildGanttDto(
                version,
                tasks,
                dependencies,
                effectiveHolidays,
                certificates,
                laborDeltaBase,
                laborDeltaSec,
                afterWorkingDays - beforeWorkingDays));
    }

    public async Task<OperationResult<IReadOnlyList<ProjectWorkHolidayDto>>> GetHolidaysAsync(
        Guid projectId,
        CancellationToken cancellationToken)
    {
        var project = await _projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken).ConfigureAwait(false);
        if (project is null)
        {
            return OperationResult.Failure<IReadOnlyList<ProjectWorkHolidayDto>>(
                OperationErrorKind.NotFound,
                "El proyecto solicitado no fue encontrado.");
        }

        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<ProjectWorkHolidayDto> dtos = holidays
            .Select(h => new ProjectWorkHolidayDto(h.Id, h.ProjectId, h.HolidayDate, h.Description))
            .ToList();

        return OperationResult.Success(dtos);
    }

    public async Task<OperationResult<ProjectWorkHolidayDto>> CreateHolidayAsync(
        Guid projectId,
        Guid? versionId,
        CreateProjectWorkHolidayRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var project = await _projectRepository.GetProjectWithVersionsAsync(projectId, cancellationToken).ConfigureAwait(false);
        if (project is null)
        {
            return OperationResult.Failure<ProjectWorkHolidayDto>(
                OperationErrorKind.NotFound,
                "El proyecto solicitado no fue encontrado.");
        }

        BudgetVersion? version = null;
        if (versionId.HasValue)
        {
            version = await _projectRepository
                .GetVersionWithTreeAsync(projectId, versionId.Value, cancellationToken)
                .ConfigureAwait(false);

            if (version is null)
            {
                return OperationResult.Failure<ProjectWorkHolidayDto>(
                    OperationErrorKind.NotFound,
                    "La versión de presupuesto solicitada no fue encontrada.");
            }

            if (!version.IsMutable)
            {
                return OperationResult.Failure<ProjectWorkHolidayDto>(
                    OperationErrorKind.Conflict,
                    $"La versión {version.VersionCode} está {version.Status.ToString().ToUpperInvariant()} y no permite modificar feriados del calendario.");
            }
        }

        var tenantId = project.TenantId ?? _tenantContext.TenantId;
        if (!tenantId.HasValue)
        {
            return OperationResult.Failure<ProjectWorkHolidayDto>(
                OperationErrorKind.Forbidden,
                "No se pudo determinar el estudio (Tenant) para registrar el feriado.");
        }

        var existingHolidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        if (existingHolidays.Any(h => h.HolidayDate == request.HolidayDate))
        {
            return OperationResult.Failure<ProjectWorkHolidayDto>(
                OperationErrorKind.Conflict,
                $"Ya existe un día no laborable registrado para la fecha {request.HolidayDate:yyyy-MM-dd}.");
        }

        ProjectWorkHoliday holiday;
        try
        {
            holiday = ProjectWorkHoliday.Create(tenantId.Value, projectId, request.HolidayDate, request.Description);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ProjectWorkHolidayDto>(OperationErrorKind.Validation, ex.Message);
        }

        var now = DateTimeOffset.UtcNow;
        try
        {
            await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
            {
                await _scheduleRepository.AddHolidayAsync(holiday, ct).ConfigureAwait(false);

                if (version is not null)
                {
                    var tasks = await _scheduleRepository.GetTasksByVersionAsync(projectId, version.Id, ct).ConfigureAwait(false);
                    var dependencies = await _scheduleRepository.GetDependenciesByVersionAsync(projectId, version.Id, ct).ConfigureAwait(false);
                    var updatedHolidays = existingHolidays.Append(holiday).ToList();
                    RecalculateScheduleAndSyncLaborApu(version, tasks, dependencies, updatedHolidays, syncLaborApu: true, now);
                }

                await _scheduleRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        tenantId,
                        _tenantContext.UserId,
                        _tenantContext.UserEmail,
                        "PROJECT_HOLIDAY_CREATED",
                        nameof(ProjectWorkHoliday),
                        holiday.Id.ToString(),
                        $"Día no laborable {holiday.HolidayDate:yyyy-MM-dd} ({holiday.Description}) agregado.",
                        now),
                    ct).ConfigureAwait(false);

                await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<ProjectWorkHolidayDto>(OperationErrorKind.Validation, ex.Message);
        }

        return OperationResult.Success(
            new ProjectWorkHolidayDto(holiday.Id, holiday.ProjectId, holiday.HolidayDate, holiday.Description));
    }

    public async Task<OperationResult<bool>> DeleteHolidayAsync(
        Guid projectId,
        Guid holidayId,
        Guid? versionId,
        CancellationToken cancellationToken)
    {
        BudgetVersion? version = null;
        if (versionId.HasValue)
        {
            version = await _projectRepository
                .GetVersionWithTreeAsync(projectId, versionId.Value, cancellationToken)
                .ConfigureAwait(false);

            if (version is null)
            {
                return OperationResult.Failure<bool>(
                    OperationErrorKind.NotFound,
                    "La versión de presupuesto solicitada no fue encontrada.");
            }

            if (!version.IsMutable)
            {
                return OperationResult.Failure<bool>(
                    OperationErrorKind.Conflict,
                    $"La versión {version.VersionCode} está {version.Status.ToString().ToUpperInvariant()} y no permite eliminar feriados del calendario.");
            }
        }

        var holiday = await _scheduleRepository
            .GetHolidayByIdAsync(projectId, holidayId, cancellationToken)
            .ConfigureAwait(false);

        if (holiday is null)
        {
            return OperationResult.Failure<bool>(
                OperationErrorKind.NotFound,
                "El día no laborable solicitado no fue encontrado.");
        }

        var now = DateTimeOffset.UtcNow;
        var existingHolidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
        {
            _scheduleRepository.RemoveHoliday(holiday);

            if (version is not null)
            {
                var tasks = await _scheduleRepository.GetTasksByVersionAsync(projectId, version.Id, ct).ConfigureAwait(false);
                var dependencies = await _scheduleRepository.GetDependenciesByVersionAsync(projectId, version.Id, ct).ConfigureAwait(false);
                var remainingHolidays = existingHolidays.Where(h => h.Id != holiday.Id).ToList();
                RecalculateScheduleAndSyncLaborApu(version, tasks, dependencies, remainingHolidays, syncLaborApu: true, now);
            }

            await _scheduleRepository.AddAuditLogAsync(
                AuditLog.Create(
                    holiday.TenantId ?? _tenantContext.TenantId,
                    _tenantContext.UserId,
                    _tenantContext.UserEmail,
                    "PROJECT_HOLIDAY_DELETED",
                    nameof(ProjectWorkHoliday),
                    holiday.Id.ToString(),
                    $"Día no laborable {holiday.HolidayDate:yyyy-MM-dd} eliminado.",
                    now),
                ct).ConfigureAwait(false);

            await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(true);
    }

    public async Task<OperationResult<ScheduleTaskDto>> CreateTaskAsync(
        Guid projectId,
        Guid versionId,
        CreateScheduleTaskRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<ScheduleTaskDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        var tenantId = version.TenantId ?? _tenantContext.TenantId;
        if (!tenantId.HasValue)
        {
            return OperationResult.Failure<ScheduleTaskDto>(
                OperationErrorKind.Forbidden,
                "No se pudo determinar el estudio (Tenant) para registrar la tarea.");
        }

        var hasCrewAssignment = request.AssignedOfficials.HasValue || request.AssignedHelpers.HasValue;
        if (!version.IsMutable && hasCrewAssignment)
        {
            return OperationResult.Failure<ScheduleTaskDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} está {version.Status.ToString().ToUpperInvariant()} y no permite asignar cuadrillas con impacto sobre el APU.");
        }

        var linkError = ValidateBudgetLinkBelongsToVersion(
            version,
            request.ProjectChapterId,
            request.ProjectSubChapterId,
            request.ProjectItemId);

        if (linkError is not null)
        {
            return OperationResult.Failure<ScheduleTaskDto>(OperationErrorKind.Validation, linkError);
        }

        var existingTasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var existingDependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var taskCode = string.IsNullOrWhiteSpace(request.TaskCode)
            ? ScheduleTask.NextCode(existingTasks.Select(t => t.TaskCode))
            : request.TaskCode.Trim().ToUpperInvariant();

        if (existingTasks.Any(t => string.Equals(t.TaskCode, taskCode, StringComparison.OrdinalIgnoreCase)))
        {
            return OperationResult.Failure<ScheduleTaskDto>(
                OperationErrorKind.Conflict,
                $"Ya existe una tarea con el código '{taskCode}' en esta versión.");
        }

        if (request.ParentSummaryTaskId.HasValue
            && !existingTasks.Any(t => t.Id == request.ParentSummaryTaskId.Value))
        {
            return OperationResult.Failure<ScheduleTaskDto>(
                OperationErrorKind.Validation,
                "La tarea resumen padre indicada no existe en esta versión.");
        }

        var sortOrder = request.SortOrder.HasValue && request.SortOrder.Value > 0
            ? request.SortOrder.Value
            : (existingTasks.Count > 0 ? existingTasks.Max(t => t.SortOrder) + 1 : 1);

        var now = DateTimeOffset.UtcNow;
        ScheduleTask created;
        List<ScheduleTaskDependency> newDependencies;

        try
        {
            var taskLevel = string.IsNullOrWhiteSpace(request.TaskLevel)
                ? (request.ProjectChapterId.HasValue && !request.ProjectItemId.HasValue && !request.ProjectSubChapterId.HasValue
                    ? ScheduleTaskLevel.ChapterSummary
                    : ScheduleTaskLevel.Item)
                : ScheduleEnumConversions.ParseTaskLevel(request.TaskLevel);

            var requestedDeps = ResolveRequestedDependencies(request.Dependencies, request.PredecessorTaskId);
            var isManualDateOverride = request.IsManualDateOverride
                ?? (!hasCrewAssignment && requestedDeps.Count == 0);

            created = ScheduleTask.Create(
                tenantId.Value,
                projectId,
                versionId,
                taskCode,
                request.Name,
                request.StartDate,
                request.EndDate,
                request.ProgressPercent,
                request.ProjectChapterId,
                request.ProjectSubChapterId,
                request.ProjectItemId,
                sortOrder,
                now,
                taskLevel,
                request.ParentSummaryTaskId,
                request.AssignedOfficials ?? 0,
                request.AssignedHelpers ?? 0,
                isManualDateOverride);

            newDependencies = BuildDependencies(tenantId.Value, created.Id, requestedDeps);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<ScheduleTaskDto>(OperationErrorKind.Validation, ex.Message);
        }

        var candidateTasks = existingTasks.Append(created).ToList();
        var candidateDependencies = existingDependencies.Concat(newDependencies).ToList();

        decimal laborDeltaBase = 0m;
        decimal laborDeltaSec = 0m;

        try
        {
            await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
            {
                var sync = RecalculateScheduleAndSyncLaborApu(
                    version,
                    candidateTasks,
                    candidateDependencies,
                    holidays,
                    syncLaborApu: version.IsMutable && hasCrewAssignment,
                    now);

                laborDeltaBase = sync.LaborCostDeltaBase;
                laborDeltaSec = sync.LaborCostDeltaSecondary;

                await _scheduleRepository.AddTaskAsync(created, ct).ConfigureAwait(false);
                if (newDependencies.Count > 0)
                {
                    await _scheduleRepository.AddDependenciesAsync(newDependencies, ct).ConfigureAwait(false);
                }

                await _scheduleRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        tenantId,
                        _tenantContext.UserId,
                        _tenantContext.UserEmail,
                        "SCHEDULE_TASK_CREATED",
                        nameof(ScheduleTask),
                        created.Id.ToString(),
                        $"Tarea {created.TaskCode} ({created.Name}) creada en {version.VersionCode}.",
                        now),
                    ct).ConfigureAwait(false);

                await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<ScheduleTaskDto>(OperationErrorKind.Validation, ex.Message);
        }

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var dto = BuildGanttDto(version, candidateTasks, candidateDependencies, holidays, certificates, laborDeltaBase, laborDeltaSec, 0)
            .Tasks
            .First(t => t.Id == created.Id);

        return OperationResult.Success(dto with
        {
            LaborCostDeltaBase = laborDeltaBase,
            LaborCostDeltaSecondary = laborDeltaSec
        });
    }

    public async Task<OperationResult<ScheduleTaskDto>> UpdateTaskAsync(
        Guid projectId,
        Guid versionId,
        Guid taskId,
        UpdateScheduleTaskRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<ScheduleTaskDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        var linkError = ValidateBudgetLinkBelongsToVersion(
            version,
            request.ProjectChapterId,
            request.ProjectSubChapterId,
            request.ProjectItemId);

        if (linkError is not null)
        {
            return OperationResult.Failure<ScheduleTaskDto>(OperationErrorKind.Validation, linkError);
        }

        var existingTasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var existingDependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var target = existingTasks.FirstOrDefault(t => t.Id == taskId);
        if (target is null)
        {
            return OperationResult.Failure<ScheduleTaskDto>(
                OperationErrorKind.NotFound,
                "La tarea de cronograma solicitada no fue encontrada.");
        }

        var crewChanged = (request.AssignedOfficials.HasValue && request.AssignedOfficials.Value != target.AssignedOfficials)
            || (request.AssignedHelpers.HasValue && request.AssignedHelpers.Value != target.AssignedHelpers);

        if (!version.IsMutable && crewChanged)
        {
            return OperationResult.Failure<ScheduleTaskDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} está {version.Status.ToString().ToUpperInvariant()} y no permite modificar cuadrillas con impacto sobre el APU.");
        }

        var tenantId = version.TenantId ?? _tenantContext.TenantId;
        if (!tenantId.HasValue)
        {
            return OperationResult.Failure<ScheduleTaskDto>(
                OperationErrorKind.Forbidden,
                "No se pudo determinar el estudio (Tenant) para actualizar la tarea.");
        }

        var now = DateTimeOffset.UtcNow;
        var currentTaskDeps = existingDependencies.Where(d => d.TaskId == target.Id).ToList();
        List<ScheduleTaskDependency> replacementDeps;

        try
        {
            ScheduleTaskLevel? parsedLevel = string.IsNullOrWhiteSpace(request.TaskLevel)
                ? null
                : ScheduleEnumConversions.ParseTaskLevel(request.TaskLevel);

            var requestedDeps = ResolveRequestedDependencies(request.Dependencies, request.PredecessorTaskId);
            replacementDeps = BuildDependencies(tenantId.Value, target.Id, requestedDeps);

            target.Update(
                request.Name,
                request.StartDate,
                request.EndDate,
                request.ProgressPercent,
                request.ProjectChapterId,
                request.ProjectSubChapterId,
                request.ProjectItemId,
                request.SortOrder ?? target.SortOrder,
                now,
                parsedLevel,
                request.ParentSummaryTaskId,
                updateParentSummaryTaskId: request.ParentSummaryTaskId.HasValue,
                request.AssignedOfficials,
                request.AssignedHelpers,
                request.IsManualDateOverride);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<ScheduleTaskDto>(OperationErrorKind.Validation, ex.Message);
        }

        var candidateDependencies = existingDependencies
            .Where(d => d.TaskId != target.Id)
            .Concat(replacementDeps)
            .ToList();

        decimal laborDeltaBase = 0m;
        decimal laborDeltaSec = 0m;

        try
        {
            await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
            {
                var sync = RecalculateScheduleAndSyncLaborApu(
                    version,
                    existingTasks,
                    candidateDependencies,
                    holidays,
                    syncLaborApu: version.IsMutable && crewChanged,
                    now);

                laborDeltaBase = sync.LaborCostDeltaBase;
                laborDeltaSec = sync.LaborCostDeltaSecondary;

                if (currentTaskDeps.Count > 0)
                {
                    _scheduleRepository.RemoveDependencies(currentTaskDeps);
                }

                if (replacementDeps.Count > 0)
                {
                    await _scheduleRepository.AddDependenciesAsync(replacementDeps, ct).ConfigureAwait(false);
                }

                await _scheduleRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        tenantId,
                        _tenantContext.UserId,
                        _tenantContext.UserEmail,
                        "SCHEDULE_TASK_UPDATED",
                        nameof(ScheduleTask),
                        target.Id.ToString(),
                        $"Tarea {target.TaskCode} ({target.Name}) actualizada en {version.VersionCode}.",
                        now),
                    ct).ConfigureAwait(false);

                await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<ScheduleTaskDto>(OperationErrorKind.Validation, ex.Message);
        }

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var dto = BuildGanttDto(version, existingTasks, candidateDependencies, holidays, certificates, laborDeltaBase, laborDeltaSec, 0)
            .Tasks
            .First(t => t.Id == target.Id);

        return OperationResult.Success(dto with
        {
            LaborCostDeltaBase = laborDeltaBase,
            LaborCostDeltaSecondary = laborDeltaSec
        });
    }

    public async Task<OperationResult<GanttChartDto>> UpdateTaskCrewAsync(
        Guid projectId,
        Guid versionId,
        Guid taskId,
        UpdateTaskCrewRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        if (!version.IsMutable)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} está {version.Status.ToString().ToUpperInvariant()} y no permite modificar cuadrillas ni recalcular costos de mano de obra.");
        }

        var existingTasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var existingDependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var target = existingTasks.FirstOrDefault(t => t.Id == taskId);
        if (target is null)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.NotFound,
                "La tarea de cronograma solicitada no fue encontrada.");
        }

        var beforeWorkingDays = existingTasks.Count > 0 ? existingTasks.Max(t => t.EarlyFinishWorkDay) : 0;

        var assignedOfficials = request.AssignedOfficials;
        var assignedHelpers = request.AssignedHelpers;

        if (request.ApplyRecommendedCrew && target.ProjectItemId.HasValue)
        {
            var linkedItem = version.Chapters
                .SelectMany(c => c.SubChapters)
                .SelectMany(s => s.Items)
                .FirstOrDefault(i => i.Id == target.ProjectItemId.Value);

            if (linkedItem is not null)
            {
                assignedOfficials = linkedItem.DefaultOfficials;
                assignedHelpers = linkedItem.DefaultHelpers;
            }
        }

        var now = DateTimeOffset.UtcNow;
        try
        {
            target.AssignCrew(assignedOfficials, assignedHelpers, now);
            target.Update(
                target.Name,
                target.StartDate,
                target.EndDate,
                target.ProgressPercent,
                target.ProjectChapterId,
                target.ProjectSubChapterId,
                target.ProjectItemId,
                target.SortOrder,
                now,
                isManualDateOverride: request.IsManualDateOverride ?? false);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
        }

        decimal laborDeltaBase = 0m;
        decimal laborDeltaSec = 0m;
        var afterWorkingDays = beforeWorkingDays;

        try
        {
            await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
            {
                var sync = RecalculateScheduleAndSyncLaborApu(
                    version,
                    existingTasks,
                    existingDependencies,
                    holidays,
                    syncLaborApu: true,
                    now);

                laborDeltaBase = sync.LaborCostDeltaBase;
                laborDeltaSec = sync.LaborCostDeltaSecondary;
                afterWorkingDays = sync.ProjectDurationWorkDays;

                await _scheduleRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        version.TenantId ?? _tenantContext.TenantId,
                        _tenantContext.UserId,
                        _tenantContext.UserEmail,
                        "SCHEDULE_TASK_CREW_UPDATED",
                        nameof(ScheduleTask),
                        target.Id.ToString(),
                        $"Cuadrilla de {target.TaskCode} actualizada a {target.AssignedOfficials} Of + {target.AssignedHelpers} Ay en {version.VersionCode}; delta plazo={afterWorkingDays - beforeWorkingDays}d, delta MO={laborDeltaBase:F2} {version.BaseCurrencyCode}.",
                        now),
                    ct).ConfigureAwait(false);

                await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
        }

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success(
            BuildGanttDto(
                version,
                existingTasks,
                existingDependencies,
                holidays,
                certificates,
                laborDeltaBase,
                laborDeltaSec,
                afterWorkingDays - beforeWorkingDays));
    }

    public async Task<OperationResult<GanttChartDto>> UpdateTaskDependenciesAsync(
        Guid projectId,
        Guid versionId,
        Guid taskId,
        UpdateTaskDependenciesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        var tenantId = version.TenantId ?? _tenantContext.TenantId;
        if (!tenantId.HasValue)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Forbidden,
                "No se pudo determinar el estudio (Tenant) para editar dependencias.");
        }

        var existingTasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var existingDependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var target = existingTasks.FirstOrDefault(t => t.Id == taskId);
        if (target is null)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.NotFound,
                "La tarea de cronograma solicitada no fue encontrada.");
        }

        var beforeWorkingDays = existingTasks.Count > 0 ? existingTasks.Max(t => t.EarlyFinishWorkDay) : 0;
        var currentTaskDeps = existingDependencies.Where(d => d.TaskId == target.Id).ToList();
        var manualInputs = (request.Dependencies ?? [])
            .Select(d => d with { IsFromTemplate = false, IsManualOverride = true })
            .ToList();

        List<ScheduleTaskDependency> replacementDeps;
        try
        {
            replacementDeps = BuildDependencies(tenantId.Value, target.Id, manualInputs);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
        }

        var candidateDependencies = existingDependencies
            .Where(d => d.TaskId != target.Id)
            .Concat(replacementDeps)
            .ToList();

        var now = DateTimeOffset.UtcNow;
        var afterWorkingDays = beforeWorkingDays;

        try
        {
            await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
            {
                var sync = RecalculateScheduleAndSyncLaborApu(
                    version,
                    existingTasks,
                    candidateDependencies,
                    holidays,
                    syncLaborApu: false,
                    now);

                afterWorkingDays = sync.ProjectDurationWorkDays;

                if (currentTaskDeps.Count > 0)
                {
                    _scheduleRepository.RemoveDependencies(currentTaskDeps);
                }

                if (replacementDeps.Count > 0)
                {
                    await _scheduleRepository.AddDependenciesAsync(replacementDeps, ct).ConfigureAwait(false);
                }

                await _scheduleRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        tenantId,
                        _tenantContext.UserId,
                        _tenantContext.UserEmail,
                        "SCHEDULE_TASK_DEPENDENCIES_UPDATED",
                        nameof(ScheduleTask),
                        target.Id.ToString(),
                        $"Dependencias manuales de {target.TaskCode} actualizadas ({replacementDeps.Count} predecesoras) en {version.VersionCode}.",
                        now),
                    ct).ConfigureAwait(false);

                await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
        }

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success(
            BuildGanttDto(
                version,
                existingTasks,
                candidateDependencies,
                holidays,
                certificates,
                0m,
                0m,
                afterWorkingDays - beforeWorkingDays));
    }

    public async Task<OperationResult<GanttChartDto>> ResetDefaultDependenciesAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        var tenantId = version.TenantId ?? _tenantContext.TenantId;
        if (!tenantId.HasValue)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Forbidden,
                "No se pudo determinar el estudio (Tenant) para restaurar precedencias.");
        }

        var existingTasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var existingDependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var sourceChapterIds = version.Chapters
            .Where(c => c.SourceCatalogChapterId.HasValue)
            .Select(c => c.SourceCatalogChapterId!.Value);
        var sourceItemIds = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .Where(i => i.SourceCatalogItemId.HasValue)
            .Select(i => i.SourceCatalogItemId!.Value);

        var precedenceMeta = await _scheduleRepository
            .GetCatalogPrecedenceMetadataAsync(sourceChapterIds, sourceItemIds, cancellationToken)
            .ConfigureAwait(false);

        var beforeWorkingDays = existingTasks.Count > 0 ? existingTasks.Max(t => t.EarlyFinishWorkDay) : 0;
        var defaultDeps = BuildCatalogDefaultDependencies(tenantId.Value, version, existingTasks, precedenceMeta);
        var now = DateTimeOffset.UtcNow;
        var afterWorkingDays = beforeWorkingDays;

        try
        {
            await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
            {
                var sync = RecalculateScheduleAndSyncLaborApu(
                    version,
                    existingTasks,
                    defaultDeps,
                    holidays,
                    syncLaborApu: false,
                    now);

                afterWorkingDays = sync.ProjectDurationWorkDays;

                if (existingDependencies.Count > 0)
                {
                    _scheduleRepository.RemoveDependencies(existingDependencies);
                }

                if (defaultDeps.Count > 0)
                {
                    await _scheduleRepository.AddDependenciesAsync(defaultDeps, ct).ConfigureAwait(false);
                }

                await _scheduleRepository.AddAuditLogAsync(
                    AuditLog.Create(
                        tenantId,
                        _tenantContext.UserId,
                        _tenantContext.UserEmail,
                        "SCHEDULE_DEFAULT_DEPENDENCIES_RESTORED",
                        nameof(BudgetVersion),
                        version.Id.ToString(),
                        $"Precedencias constructivas de catálogo restauradas ({defaultDeps.Count} enlaces) en {version.VersionCode}.",
                        now),
                    ct).ConfigureAwait(false);

                await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
        }

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success(
            BuildGanttDto(
                version,
                existingTasks,
                defaultDeps,
                holidays,
                certificates,
                0m,
                0m,
                afterWorkingDays - beforeWorkingDays));
    }

    public async Task<OperationResult<GanttChartDto>> RecalculateScheduleAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        if (!version.IsMutable)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} está {version.Status.ToString().ToUpperInvariant()} y no permite recalcular el cronograma con impacto sobre el APU.");
        }

        var tasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var dependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var beforeWorkingDays = tasks.Count > 0 ? tasks.Max(t => t.EarlyFinishWorkDay) : 0;
        var now = DateTimeOffset.UtcNow;
        decimal laborDeltaBase = 0m;
        decimal laborDeltaSec = 0m;
        var afterWorkingDays = beforeWorkingDays;

        try
        {
            await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
            {
                var sync = RecalculateScheduleAndSyncLaborApu(
                    version,
                    tasks,
                    dependencies,
                    holidays,
                    syncLaborApu: true,
                    now);

                laborDeltaBase = sync.LaborCostDeltaBase;
                laborDeltaSec = sync.LaborCostDeltaSecondary;
                afterWorkingDays = sync.ProjectDurationWorkDays;

                await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
        }

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success(
            BuildGanttDto(
                version,
                tasks,
                dependencies,
                holidays,
                certificates,
                laborDeltaBase,
                laborDeltaSec,
                afterWorkingDays - beforeWorkingDays));
    }

    public async Task<OperationResult<bool>> DeleteTaskAsync(
        Guid projectId,
        Guid versionId,
        Guid taskId,
        CancellationToken cancellationToken)
    {
        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<bool>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        var existingTasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var existingDependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        var target = existingTasks.FirstOrDefault(t => t.Id == taskId);
        if (target is null)
        {
            return OperationResult.Failure<bool>(
                OperationErrorKind.NotFound,
                "La tarea de cronograma solicitada no fue encontrada.");
        }

        var dependentEdge = existingDependencies.FirstOrDefault(d => d.PredecessorTaskId == taskId);
        if (dependentEdge is not null)
        {
            var dependentTask = existingTasks.FirstOrDefault(t => t.Id == dependentEdge.TaskId);
            var dependentCode = dependentTask?.TaskCode ?? dependentEdge.TaskId.ToString();
            return OperationResult.Failure<bool>(
                OperationErrorKind.Conflict,
                $"No se puede eliminar la tarea '{target.TaskCode}' porque es predecesora de '{dependentCode}'. Retire primero la dependencia.");
        }

        _scheduleRepository.RemoveTask(target);
        await _scheduleRepository.AddAuditLogAsync(
            AuditLog.Create(
                version.TenantId ?? _tenantContext.TenantId,
                _tenantContext.UserId,
                _tenantContext.UserEmail,
                "SCHEDULE_TASK_DELETED",
                nameof(ScheduleTask),
                target.Id.ToString(),
                $"Tarea {target.TaskCode} eliminada de {version.VersionCode}.",
                DateTimeOffset.UtcNow),
            cancellationToken).ConfigureAwait(false);

        await _scheduleRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(true);
    }

    public async Task<OperationResult<GanttChartDto>> AutoGenerateFromBudgetAsync(
        Guid projectId,
        Guid versionId,
        AutoGenerateGanttRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.StartDate == default)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Validation,
                "La fecha de inicio de obra es obligatoria para autogenerar el cronograma.");
        }

        var durationDays = request.DefaultDurationDays > 0 ? request.DefaultDurationDays : 10;
        if (durationDays > 3650)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Validation,
                "La duración predeterminada por tarea no puede superar 3650 días.");
        }

        var mode = string.IsNullOrWhiteSpace(request.Level)
            ? "CHAPTER_WITH_ITEMS"
            : request.Level.Trim().ToUpperInvariant();

        if (!string.Equals(mode, "CHAPTER_WITH_ITEMS", StringComparison.Ordinal)
            && !string.Equals(mode, "CHAPTER_ONLY", StringComparison.Ordinal)
            && !string.Equals(mode, "CHAPTERS", StringComparison.Ordinal)
            && !string.Equals(mode, "ITEMS", StringComparison.Ordinal))
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Validation,
                "El modo de autogeneración debe ser 'CHAPTER_WITH_ITEMS', 'CHAPTER_ONLY', 'CHAPTERS' o 'ITEMS'.");
        }

        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        if (request.SyncLaborToApu && !version.IsMutable)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Conflict,
                $"La versión {version.VersionCode} está {version.Status.ToString().ToUpperInvariant()} y no permite sincronizar costos de mano de obra al APU.");
        }

        var tenantId = version.TenantId ?? _tenantContext.TenantId;
        if (!tenantId.HasValue)
        {
            return OperationResult.Failure<GanttChartDto>(
                OperationErrorKind.Forbidden,
                "No se pudo determinar el estudio (Tenant) para autogenerar tareas.");
        }

        var existingTasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var existingDependencies = await _scheduleRepository
            .GetDependenciesByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var sourceChapterIds = version.Chapters
            .Where(c => c.SourceCatalogChapterId.HasValue)
            .Select(c => c.SourceCatalogChapterId!.Value);
        var sourceItemIds = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .Where(i => i.SourceCatalogItemId.HasValue)
            .Select(i => i.SourceCatalogItemId!.Value);

        var precedenceMeta = await _scheduleRepository
            .GetCatalogPrecedenceMetadataAsync(sourceChapterIds, sourceItemIds, cancellationToken)
            .ConfigureAwait(false);

        var baseTasks = request.ReplaceExisting ? [] : existingTasks.ToList();
        var baseDependencies = request.ReplaceExisting ? [] : existingDependencies.ToList();

        var existingCodes = new HashSet<string>(baseTasks.Select(t => t.TaskCode), StringComparer.OrdinalIgnoreCase);
        var existingChapterSummaryByChapterId = baseTasks
            .Where(t => t.ProjectChapterId.HasValue)
            .GroupBy(t => t.ProjectChapterId!.Value)
            .ToDictionary(g => g.Key, g => g.First());
        var linkedItemIds = baseTasks
            .Where(t => t.ProjectItemId.HasValue)
            .Select(t => t.ProjectItemId!.Value)
            .ToHashSet();

        var newTasks = new List<ScheduleTask>();
        var newDependencies = new List<ScheduleTaskDependency>();
        var cursorStart = baseTasks.Count > 0
            ? baseTasks.Max(t => t.EndDate).AddDays(1)
            : request.StartDate;
        var nextSortOrder = baseTasks.Count > 0 ? baseTasks.Max(t => t.SortOrder) + 1 : 1;
        Guid? previousTaskId = baseTasks.Count > 0 ? baseTasks[^1].Id : null;
        var now = DateTimeOffset.UtcNow;

        var useConstructivePrecedences = string.Equals(mode, "CHAPTER_WITH_ITEMS", StringComparison.Ordinal)
            || string.Equals(mode, "CHAPTER_ONLY", StringComparison.Ordinal);

        if (string.Equals(mode, "CHAPTER_WITH_ITEMS", StringComparison.Ordinal))
        {
            foreach (var chapter in version.Chapters.OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal))
            {
                var activeItems = chapter.SubChapters
                    .OrderBy(s => s.SortOrder).ThenBy(s => s.Code, StringComparer.Ordinal)
                    .SelectMany(s => s.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Code, StringComparer.Ordinal))
                    .Where(i => i.Quantity > 0m)
                    .ToList();

                if (!existingChapterSummaryByChapterId.TryGetValue(chapter.Id, out var summaryTask))
                {
                    var summaryCode = ScheduleTask.NextCode(existingCodes);
                    existingCodes.Add(summaryCode);

                    var fallbackEnd = request.StartDate.AddDays(Math.Max(0, durationDays - 1));
                    summaryTask = ScheduleTask.Create(
                        tenantId.Value,
                        projectId,
                        versionId,
                        summaryCode,
                        $"{chapter.Code} — {chapter.Name}",
                        request.StartDate,
                        fallbackEnd,
                        0m,
                        chapter.Id,
                        null,
                        null,
                        nextSortOrder++,
                        now,
                        ScheduleTaskLevel.ChapterSummary,
                        parentSummaryTaskId: null,
                        assignedOfficials: 0,
                        assignedHelpers: 0,
                        isManualDateOverride: false);

                    if (activeItems.Count == 0)
                    {
                        summaryTask.ApplyDurationCalculation(durationDays, durationDays, 0.000000m, now);
                    }

                    newTasks.Add(summaryTask);
                    existingChapterSummaryByChapterId[chapter.Id] = summaryTask;
                }

                foreach (var item in activeItems)
                {
                    if (linkedItemIds.Contains(item.Id))
                    {
                        continue;
                    }

                    var itemCode = ScheduleTask.NextCode(existingCodes);
                    existingCodes.Add(itemCode);

                    var hasProductivity = item.OfficialHoursPerUnit > 0m || item.HelperHoursPerUnit > 0m;
                    var defaultOf = hasProductivity ? item.DefaultOfficials : 0;
                    var defaultAy = hasProductivity ? item.DefaultHelpers : 0;

                    var itemTask = ScheduleTask.Create(
                        tenantId.Value,
                        projectId,
                        versionId,
                        itemCode,
                        $"{item.Code} — {item.Name}",
                        request.StartDate,
                        request.StartDate.AddDays(Math.Max(0, durationDays - 1)),
                        0m,
                        null,
                        null,
                        item.Id,
                        nextSortOrder++,
                        now,
                        ScheduleTaskLevel.Item,
                        parentSummaryTaskId: summaryTask.Id,
                        assignedOfficials: defaultOf,
                        assignedHelpers: defaultAy,
                        isManualDateOverride: false);

                    if (!hasProductivity)
                    {
                        itemTask.ApplyDurationCalculation(durationDays, durationDays, 0.000000m, now);
                    }

                    newTasks.Add(itemTask);
                    linkedItemIds.Add(item.Id);
                }
            }
        }
        else if (string.Equals(mode, "CHAPTER_ONLY", StringComparison.Ordinal))
        {
            foreach (var chapter in version.Chapters.OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal))
            {
                if (existingChapterSummaryByChapterId.ContainsKey(chapter.Id))
                {
                    continue;
                }

                var code = ScheduleTask.NextCode(existingCodes);
                existingCodes.Add(code);

                var estimatedRaw = EstimateChapterWorkingDays(chapter, version.WorkdayHours, durationDays);
                var estimatedScheduled = Math.Max(1, (int)Math.Ceiling(estimatedRaw));
                var remainder = MoneyRounding.RoundRate(estimatedScheduled - estimatedRaw);

                var task = ScheduleTask.Create(
                    tenantId.Value,
                    projectId,
                    versionId,
                    code,
                    $"{chapter.Code} — {chapter.Name}",
                    request.StartDate,
                    request.StartDate.AddDays(Math.Max(0, estimatedScheduled - 1)),
                    0m,
                    chapter.Id,
                    null,
                    null,
                    nextSortOrder++,
                    now,
                    ScheduleTaskLevel.ChapterSummary,
                    parentSummaryTaskId: null,
                    assignedOfficials: 0,
                    assignedHelpers: 0,
                    isManualDateOverride: false);

                task.ApplyDurationCalculation(estimatedRaw, estimatedScheduled, remainder, now);
                newTasks.Add(task);
                existingChapterSummaryByChapterId[chapter.Id] = task;
            }
        }
        else if (string.Equals(mode, "CHAPTERS", StringComparison.Ordinal))
        {
            foreach (var chapter in version.Chapters.OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal))
            {
                if (existingChapterSummaryByChapterId.ContainsKey(chapter.Id))
                {
                    continue;
                }

                var code = ScheduleTask.NextCode(existingCodes);
                existingCodes.Add(code);

                var endDate = cursorStart.AddDays(durationDays - 1);
                var task = ScheduleTask.Create(
                    tenantId.Value,
                    projectId,
                    versionId,
                    code,
                    $"{chapter.Code} — {chapter.Name}",
                    cursorStart,
                    endDate,
                    0m,
                    chapter.Id,
                    null,
                    null,
                    nextSortOrder++,
                    now,
                    ScheduleTaskLevel.ChapterSummary,
                    parentSummaryTaskId: null,
                    assignedOfficials: 0,
                    assignedHelpers: 0,
                    isManualDateOverride: true);

                newTasks.Add(task);
                if (previousTaskId.HasValue)
                {
                    newDependencies.Add(ScheduleTaskDependency.Create(
                        tenantId.Value,
                        task.Id,
                        previousTaskId.Value,
                        ScheduleDependencyType.FS,
                        lagDays: 0,
                        isFromTemplate: false,
                        isManualOverride: false));
                }

                previousTaskId = task.Id;
                cursorStart = endDate.AddDays(1);
            }
        }
        else
        {
            var orderedItems = version.Chapters
                .OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal)
                .SelectMany(c => c.SubChapters.OrderBy(s => s.SortOrder).ThenBy(s => s.Code, StringComparer.Ordinal))
                .SelectMany(s => s.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Code, StringComparer.Ordinal));

            foreach (var item in orderedItems)
            {
                if (linkedItemIds.Contains(item.Id))
                {
                    continue;
                }

                var code = ScheduleTask.NextCode(existingCodes);
                existingCodes.Add(code);

                var hasProductivity = item.OfficialHoursPerUnit > 0m || item.HelperHoursPerUnit > 0m;
                var endDate = cursorStart.AddDays(durationDays - 1);
                var task = ScheduleTask.Create(
                    tenantId.Value,
                    projectId,
                    versionId,
                    code,
                    $"{item.Code} — {item.Name}",
                    cursorStart,
                    endDate,
                    0m,
                    null,
                    null,
                    item.Id,
                    nextSortOrder++,
                    now,
                    ScheduleTaskLevel.Item,
                    parentSummaryTaskId: null,
                    assignedOfficials: hasProductivity && version.IsMutable ? item.DefaultOfficials : 0,
                    assignedHelpers: hasProductivity && version.IsMutable ? item.DefaultHelpers : 0,
                    isManualDateOverride: !(hasProductivity && version.IsMutable));

                newTasks.Add(task);
                if (previousTaskId.HasValue)
                {
                    newDependencies.Add(ScheduleTaskDependency.Create(
                        tenantId.Value,
                        task.Id,
                        previousTaskId.Value,
                        ScheduleDependencyType.FS,
                        lagDays: item.TechnicalLagDays,
                        isFromTemplate: false,
                        isManualOverride: false));
                }

                previousTaskId = task.Id;
                cursorStart = endDate.AddDays(1);
            }
        }

        var combinedTasks = baseTasks.Concat(newTasks).ToList();

        if (useConstructivePrecedences && newTasks.Count > 0)
        {
            var catalogDeps = BuildCatalogDefaultDependencies(tenantId.Value, version, combinedTasks, precedenceMeta);
            var existingPairs = baseDependencies
                .Select(d => (d.TaskId, d.PredecessorTaskId))
                .ToHashSet();

            foreach (var dep in catalogDeps)
            {
                if (existingPairs.Add((dep.TaskId, dep.PredecessorTaskId)))
                {
                    newDependencies.Add(dep);
                }
            }
        }

        var combinedDeps = baseDependencies.Concat(newDependencies).ToList();
        decimal laborDeltaBase = 0m;
        decimal laborDeltaSec = 0m;

        if (newTasks.Count > 0 || request.ReplaceExisting)
        {
            try
            {
                await _scheduleRepository.ExecuteInTransactionAsync(async ct =>
                {
                    if (request.ReplaceExisting)
                    {
                        if (existingDependencies.Count > 0)
                        {
                            _scheduleRepository.RemoveDependencies(existingDependencies);
                        }

                        if (existingTasks.Count > 0)
                        {
                            _scheduleRepository.RemoveTasks(existingTasks);
                        }
                    }

                    if (version.IsMutable)
                    {
                        version.UpdateWorkCalendar(
                            version.WorkdayHours,
                            version.IncludeSaturdays,
                            request.StartDate,
                            now);
                    }

                    var sync = RecalculateScheduleAndSyncLaborApu(
                        version,
                        combinedTasks,
                        combinedDeps,
                        holidays,
                        syncLaborApu: request.SyncLaborToApu && version.IsMutable,
                        now);

                    laborDeltaBase = sync.LaborCostDeltaBase;
                    laborDeltaSec = sync.LaborCostDeltaSecondary;

                    if (newTasks.Count > 0)
                    {
                        await _scheduleRepository.AddTasksAsync(newTasks, ct).ConfigureAwait(false);
                    }

                    if (newDependencies.Count > 0)
                    {
                        await _scheduleRepository.AddDependenciesAsync(newDependencies, ct).ConfigureAwait(false);
                    }

                    await _scheduleRepository.AddAuditLogAsync(
                        AuditLog.Create(
                            tenantId,
                            _tenantContext.UserId,
                            _tenantContext.UserEmail,
                            "SCHEDULE_AUTOGENERATED",
                            nameof(ScheduleTask),
                            versionId.ToString(),
                            $"Autogeneradas {newTasks.Count} tareas y {newDependencies.Count} precedencias ({mode}) en {version.VersionCode}.",
                            now),
                        ct).ConfigureAwait(false);

                    await _scheduleRepository.SaveChangesAsync(ct).ConfigureAwait(false);
                }, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return OperationResult.Failure<GanttChartDto>(OperationErrorKind.Validation, ex.Message);
            }
        }

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success(
            BuildGanttDto(version, combinedTasks, combinedDeps, holidays, certificates, laborDeltaBase, laborDeltaSec, 0));
    }

    public async Task<OperationResult<InvestmentCurveDto>> GetInvestmentCurveAsync(
        Guid projectId,
        Guid versionId,
        string? currencyMode,
        string? indexType,
        string? basePeriod,
        CancellationToken cancellationToken)
    {
        var version = await _projectRepository
            .GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            return OperationResult.Failure<InvestmentCurveDto>(
                OperationErrorKind.NotFound,
                "La versión de presupuesto solicitada no fue encontrada.");
        }

        return await GetInvestmentCurveFromVersionAsync(
            version,
            currencyMode,
            indexType,
            basePeriod,
            cancellationToken).ConfigureAwait(false);
    }

    internal async Task<OperationResult<InvestmentCurveDto>> GetInvestmentCurveFromVersionAsync(
        BudgetVersion version,
        string? currencyMode,
        string? indexType,
        string? basePeriod,
        CancellationToken cancellationToken)
    {
        var projectId = version.ProjectId;
        var versionId = version.Id;

        var tasks = await _scheduleRepository
            .GetTasksByVersionAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);

        var certificates = await _certificateRepository
            .GetByProjectWithLinesAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        var actualExpenses = await _actualExpenseRepository
            .GetExpensesAsync(projectId, versionId, null, cancellationToken)
            .ConfigureAwait(false);

        var priceIndices = await _economicsRepository
            .GetPriceIndicesAsync(null, cancellationToken)
            .ConfigureAwait(false);

        var holidays = await _scheduleRepository
            .GetHolidaysByProjectAsync(projectId, cancellationToken)
            .ConfigureAwait(false);

        InvestmentCurveResult result;
        try
        {
            result = InvestmentCurveCalculator.Calculate(
                version,
                tasks,
                certificates,
                actualExpenses,
                priceIndices,
                currencyMode ?? "BASE",
                indexType ?? "NONE",
                basePeriod,
                holidays);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<InvestmentCurveDto>(OperationErrorKind.Validation, ex.Message);
        }

        var dto = new InvestmentCurveDto(
            result.ProjectId,
            result.BudgetVersionId,
            result.VersionCode,
            result.CurrencyMode,
            result.CurrencyCode,
            result.IndexType,
            result.BaseIndexPeriodCode,
            result.AppliedExchangeRateValue,
            result.AppliedExchangeRateDate,
            result.BudgetDirectTotal,
            result.ScheduledPlannedTotal,
            result.UnscheduledBudgetAmount,
            result.PlannedAdjustedTotal,
            result.CertifiedTotal,
            result.ActualPaidTotal,
            result.Points.Select(p => new InvestmentCurvePointDto(
                p.PeriodCode,
                p.Year,
                p.Month,
                p.IndexFactorApplied,
                p.PlannedMonthly,
                p.PlannedCumulative,
                p.PlannedAdjustedMonthly,
                p.PlannedAdjustedCumulative,
                p.CertifiedMonthly,
                p.CertifiedCumulative,
                p.ActualPaidMonthly,
                p.ActualPaidCumulative,
                p.CertifiedVsPlannedVariance,
                p.ActualVsPlannedVariance,
                p.ActualVsCertifiedVariance)).ToList());

        return OperationResult.Success(dto);
    }

    private static decimal EstimateChapterWorkingDays(
        ProjectChapter chapter,
        decimal workdayHours,
        int fallbackDurationDays)
    {
        var activeItems = chapter.SubChapters
            .SelectMany(s => s.Items)
            .Where(i => i.Quantity > 0m && (i.OfficialHoursPerUnit > 0m || i.HelperHoursPerUnit > 0m))
            .ToList();

        if (activeItems.Count == 0)
        {
            return MoneyRounding.RoundRate(fallbackDurationDays);
        }

        var sumRaw = 0.000000m;
        foreach (var item in activeItems)
        {
            var ofCount = item.OfficialHoursPerUnit > 0m ? Math.Max(1, item.DefaultOfficials) : 0;
            var ayCount = item.HelperHoursPerUnit > 0m ? Math.Max(1, item.DefaultHelpers) : 0;
            var calc = LaborDurationCalculator.Calculate(new LaborDurationInput(
                item.Quantity,
                item.OfficialHoursPerUnit,
                item.HelperHoursPerUnit,
                item.LaborConditioningFactor,
                ofCount,
                ayCount,
                workdayHours,
                item.DefaultOfficials,
                item.DefaultHelpers,
                item.RecommendedMaxCrews));
            sumRaw = MoneyRounding.RoundRate(sumRaw + calc.RawDurationDays);
        }

        return sumRaw > 0m ? sumRaw : MoneyRounding.RoundRate(fallbackDurationDays);
    }

    private static List<ScheduleTaskDependency> BuildCatalogDefaultDependencies(
        Guid tenantId,
        BudgetVersion version,
        IReadOnlyList<ScheduleTask> tasks,
        CatalogPrecedenceMetadata precedenceMeta)
    {
        var chaptersById = version.Chapters.ToDictionary(c => c.Id);
        var itemsById = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .ToDictionary(i => i.Id);

        // Map (TemplateId, CatalogChapterCode) -> CHAPTER_SUMMARY ScheduleTask
        var summaryByTemplateAndCode = new Dictionary<(Guid TemplateId, string ChapterCode), ScheduleTask>();
        foreach (var task in tasks.Where(t => t.ProjectChapterId.HasValue))
        {
            if (chaptersById.TryGetValue(task.ProjectChapterId!.Value, out var projectChapter)
                && projectChapter.SourceCatalogChapterId.HasValue
                && precedenceMeta.ChapterSources.TryGetValue(projectChapter.SourceCatalogChapterId.Value, out var src))
            {
                summaryByTemplateAndCode.TryAdd((src.TemplateId, src.CatalogChapterCode), task);
            }
        }

        // Map (TemplateId, CatalogItemCode) -> ITEM ScheduleTask
        var itemTaskByTemplateAndCode = new Dictionary<(Guid TemplateId, string ItemCode), ScheduleTask>();
        foreach (var task in tasks.Where(t => t.ProjectItemId.HasValue))
        {
            if (itemsById.TryGetValue(task.ProjectItemId!.Value, out var projectItem)
                && projectItem.SourceCatalogItemId.HasValue
                && precedenceMeta.ItemSources.TryGetValue(projectItem.SourceCatalogItemId.Value, out var src))
            {
                itemTaskByTemplateAndCode.TryAdd((src.TemplateId, src.CatalogItemCode), task);
            }
        }

        var result = new List<ScheduleTaskDependency>();
        var seenPairs = new HashSet<(Guid TaskId, Guid PredecessorTaskId)>();

        // 1. Chapter-level constructive precedences (between CHAPTER_SUMMARY tasks)
        foreach (var chDep in precedenceMeta.ChapterDependencies)
        {
            if (!summaryByTemplateAndCode.TryGetValue((chDep.TemplateId, chDep.ChapterCode), out var succTask)
                || !summaryByTemplateAndCode.TryGetValue((chDep.TemplateId, chDep.PredecessorChapterCode), out var predTask))
            {
                continue;
            }

            if (succTask.Id == predTask.Id || !seenPairs.Add((succTask.Id, predTask.Id)))
            {
                continue;
            }

            result.Add(ScheduleTaskDependency.Create(
                tenantId,
                succTask.Id,
                predTask.Id,
                chDep.DependencyType,
                chDep.LagDays,
                isFromTemplate: true,
                isManualOverride: false));
        }

        // 2. Item-level constructive precedences (between ITEM tasks)
        foreach (var itemDep in precedenceMeta.ItemDependencies)
        {
            if (!itemTaskByTemplateAndCode.TryGetValue((itemDep.TemplateId, itemDep.ItemCode), out var succTask)
                || !itemTaskByTemplateAndCode.TryGetValue((itemDep.TemplateId, itemDep.PredecessorItemCode), out var predTask))
            {
                continue;
            }

            if (succTask.Id == predTask.Id || !seenPairs.Add((succTask.Id, predTask.Id)))
            {
                continue;
            }

            result.Add(ScheduleTaskDependency.Create(
                tenantId,
                succTask.Id,
                predTask.Id,
                itemDep.DependencyType,
                itemDep.LagDays,
                isFromTemplate: true,
                isManualOverride: false));
        }

        return result;
    }

    private static (decimal LaborCostDeltaBase, decimal LaborCostDeltaSecondary, int ProjectDurationWorkDays) RecalculateScheduleAndSyncLaborApu(
        BudgetVersion version,
        IReadOnlyList<ScheduleTask> tasks,
        IReadOnlyList<ScheduleTaskDependency> dependencies,
        IReadOnlyList<ProjectWorkHoliday> holidays,
        bool syncLaborApu,
        DateTimeOffset now)
    {
        if (tasks.Count == 0)
        {
            return (0.0000m, 0.0000m, 0);
        }

        var beforeTree = BudgetCalculationEngine.Calculate(version);
        var beforeLaborBase = beforeTree.LaborDirectTotal;
        var beforeLaborSec = beforeTree.LaborDirectTotalSecondary;

        var itemsById = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .ToDictionary(i => i.Id);

        var anyApuMutated = false;

        foreach (var task in tasks)
        {
            if (!task.ProjectItemId.HasValue || !itemsById.TryGetValue(task.ProjectItemId.Value, out var item))
            {
                continue;
            }

            var hasSplitHours = item.OfficialHoursPerUnit > 0m || item.HelperHoursPerUnit > 0m;
            var hasCrew = task.AssignedOfficials > 0 || task.AssignedHelpers > 0;
            if (!hasSplitHours && !hasCrew)
            {
                continue;
            }

            if (hasSplitHours && (!task.IsManualDateOverride || hasCrew))
            {
                var durationResult = LaborDurationCalculator.Calculate(new LaborDurationInput(
                    item.Quantity,
                    item.OfficialHoursPerUnit,
                    item.HelperHoursPerUnit,
                    item.LaborConditioningFactor,
                    task.AssignedOfficials,
                    task.AssignedHelpers,
                    version.WorkdayHours,
                    item.DefaultOfficials,
                    item.DefaultHelpers,
                    item.RecommendedMaxCrews));

                task.ApplyDurationCalculation(
                    durationResult.RawDurationDays,
                    durationResult.ScheduledDurationDays,
                    durationResult.RoundingRemainderDays,
                    now);

                if (syncLaborApu && version.IsMutable)
                {
                    if (SynchronizeItemLaborApuLines(item, durationResult))
                    {
                        anyApuMutated = true;
                    }
                }
            }
        }

        var calendarStart = version.ProjectStartDate
            ?? tasks.Min(t => t.StartDate);
        var calendar = new WorkCalendar(
            calendarStart,
            version.IncludeSaturdays,
            holidays.Select(h => h.HolidayDate));

        var cpmInputs = tasks.Select(t =>
        {
            var trade = t.ProjectItemId.HasValue && itemsById.TryGetValue(t.ProjectItemId.Value, out var item)
                ? item.LaborTrade
                : LaborTradeCatalog.DefaultCode;

            var scheduledDur = t.ScheduledDurationDays > 0 || t.RawDurationDays > 0m
                ? t.ScheduledDurationDays
                : (t.IsManualDateOverride
                    ? Math.Max(1, calendar.EnumerateWorkDatesInRange(t.StartDate, t.EndDate).Count)
                    : Math.Max(0, t.DurationDays));

            return new CpmTaskInput(
                t.Id,
                t.TaskCode,
                t.TaskLevel,
                t.ParentSummaryTaskId,
                scheduledDur,
                t.RawDurationDays,
                t.RoundingRemainderDays,
                t.AssignedOfficials,
                t.AssignedHelpers,
                trade,
                t.IsManualDateOverride,
                t.StartDate,
                t.EndDate);
        }).ToList();

        var cpmDeps = dependencies.Select(d => new CpmDependencyInput(
            d.TaskId,
            d.PredecessorTaskId,
            d.DependencyType,
            d.LagDays)).ToList();

        var cpmResult = CriticalPathScheduler.Calculate(cpmInputs, cpmDeps, calendar);

        var summaryParentIds = tasks
            .Where(t => t.ParentSummaryTaskId.HasValue)
            .Select(t => t.ParentSummaryTaskId!.Value)
            .ToHashSet();

        foreach (var task in tasks)
        {
            if (!cpmResult.TasksById.TryGetValue(task.Id, out var scheduled))
            {
                continue;
            }

            if (summaryParentIds.Contains(task.Id))
            {
                task.ApplySummaryRollup(
                    scheduled.StartDate,
                    scheduled.EndDate,
                    scheduled.RawDurationDays,
                    scheduled.ScheduledDurationDays,
                    scheduled.RoundingRemainderDays,
                    scheduled.EarlyStartWorkDay,
                    scheduled.EarlyFinishWorkDay,
                    scheduled.LateStartWorkDay,
                    scheduled.LateFinishWorkDay,
                    scheduled.TotalFloatDays,
                    scheduled.FreeFloatDays,
                    scheduled.IsCritical,
                    now);
            }
            else
            {
                task.ApplyCpmSchedule(
                    scheduled.StartDate,
                    scheduled.EndDate,
                    scheduled.EarlyStartWorkDay,
                    scheduled.EarlyFinishWorkDay,
                    scheduled.LateStartWorkDay,
                    scheduled.LateFinishWorkDay,
                    scheduled.TotalFloatDays,
                    scheduled.FreeFloatDays,
                    scheduled.IsCritical,
                    now);
            }
        }

        if (anyApuMutated && version.IsMutable)
        {
            var summary = IndirectAndFeeCalculationEngine.RecalculateAndApply(version);
            version.Touch(now);

            var deltaBase = MoneyRounding.RoundCurrency(summary.DirectBudget.LaborDirectTotal - beforeLaborBase);
            var deltaSec = MoneyRounding.RoundCurrency(summary.DirectBudget.LaborDirectTotalSecondary - beforeLaborSec);
            return (deltaBase, deltaSec, cpmResult.ProjectDurationWorkDays);
        }

        return (0.0000m, 0.0000m, cpmResult.ProjectDurationWorkDays);
    }

    private static bool SynchronizeItemLaborApuLines(ProjectItem item, LaborDurationResult durationResult)
    {
        var laborLines = item.Resources
            .Where(r => r.ResourceType == ResourceType.Labor)
            .OrderBy(r => r.ResourceCode, StringComparer.Ordinal)
            .ToList();

        if (laborLines.Count == 0)
        {
            return false;
        }

        var helperLines = laborLines.Where(IsHelperLaborResource).ToList();
        var officialLines = laborLines.Where(l => !IsHelperLaborResource(l) && IsOfficialLaborResource(l)).ToList();
        var otherLaborLines = laborLines.Where(l => !helperLines.Contains(l) && !officialLines.Contains(l)).ToList();

        var mutated = false;

        if (officialLines.Count > 0 && helperLines.Count > 0)
        {
            if (durationResult.EffectiveBilledOfficialHoursPerUnit > 0m)
            {
                var splitOfficial = MoneyRounding.RoundRate(durationResult.EffectiveBilledOfficialHoursPerUnit / officialLines.Count);
                foreach (var line in officialLines)
                {
                    if (line.Yield != splitOfficial && splitOfficial > 0m)
                    {
                        line.Update(line.ResourceName, line.Unit, line.CurrencyCode, line.UnitPrice, splitOfficial, line.WastePercentage);
                        mutated = true;
                    }
                }
            }

            if (durationResult.EffectiveBilledHelperHoursPerUnit > 0m)
            {
                var splitHelper = MoneyRounding.RoundRate(durationResult.EffectiveBilledHelperHoursPerUnit / helperLines.Count);
                foreach (var line in helperLines)
                {
                    if (line.Yield != splitHelper && splitHelper > 0m)
                    {
                        line.Update(line.ResourceName, line.Unit, line.CurrencyCode, line.UnitPrice, splitHelper, line.WastePercentage);
                        mutated = true;
                    }
                }
            }

            return mutated;
        }

        if (officialLines.Count > 0 && helperLines.Count == 0)
        {
            var targetHours = durationResult.EffectiveHelperHoursPerUnit == 0m
                ? durationResult.EffectiveBilledOfficialHoursPerUnit
                : MoneyRounding.RoundRate(durationResult.EffectiveBilledOfficialHoursPerUnit + durationResult.EffectiveBilledHelperHoursPerUnit);

            if (targetHours > 0m)
            {
                var split = MoneyRounding.RoundRate(targetHours / officialLines.Count);
                foreach (var line in officialLines)
                {
                    if (line.Yield != split && split > 0m)
                    {
                        line.Update(line.ResourceName, line.Unit, line.CurrencyCode, line.UnitPrice, split, line.WastePercentage);
                        mutated = true;
                    }
                }
            }

            return mutated;
        }

        if (helperLines.Count > 0 && officialLines.Count == 0 && otherLaborLines.Count == 0)
        {
            if (durationResult.EffectiveBilledHelperHoursPerUnit > 0m)
            {
                var split = MoneyRounding.RoundRate(durationResult.EffectiveBilledHelperHoursPerUnit / helperLines.Count);
                foreach (var line in helperLines)
                {
                    if (line.Yield != split && split > 0m)
                    {
                        line.Update(line.ResourceName, line.Unit, line.CurrencyCode, line.UnitPrice, split, line.WastePercentage);
                        mutated = true;
                    }
                }
            }

            return mutated;
        }

        var combinedTarget = MoneyRounding.RoundRate(
            durationResult.EffectiveBilledOfficialHoursPerUnit + durationResult.EffectiveBilledHelperHoursPerUnit);
        if (combinedTarget > 0m && otherLaborLines.Count > 0)
        {
            var split = MoneyRounding.RoundRate(combinedTarget / otherLaborLines.Count);
            foreach (var line in otherLaborLines)
            {
                if (line.Yield != split && split > 0m)
                {
                    line.Update(line.ResourceName, line.Unit, line.CurrencyCode, line.UnitPrice, split, line.WastePercentage);
                    mutated = true;
                }
            }
        }

        return mutated;
    }

    private static bool IsHelperLaborResource(ProjectItemResource resource)
    {
        var name = resource.ResourceName.ToUpperInvariant();
        var code = resource.ResourceCode.ToUpperInvariant();
        return name.Contains("AYUD", StringComparison.Ordinal)
            || name.Contains("PEON", StringComparison.Ordinal)
            || name.Contains("PEÓN", StringComparison.Ordinal)
            || code.Contains("-AY", StringComparison.Ordinal);
    }

    private static bool IsOfficialLaborResource(ProjectItemResource resource)
    {
        var name = resource.ResourceName.ToUpperInvariant();
        var code = resource.ResourceCode.ToUpperInvariant();
        return name.Contains("OFIC", StringComparison.Ordinal)
            || name.Contains("CAPATAZ", StringComparison.Ordinal)
            || name.Contains("MAESTRO", StringComparison.Ordinal)
            || name.Contains("INSTALAD", StringComparison.Ordinal)
            || name.Contains("TECNIC", StringComparison.Ordinal)
            || name.Contains("TÉCNIC", StringComparison.Ordinal)
            || code.Contains("-OF", StringComparison.Ordinal);
    }

    private static List<ScheduleTaskDependencyInput> ResolveRequestedDependencies(
        IReadOnlyList<ScheduleTaskDependencyInput>? dependencies,
        Guid? legacyPredecessorTaskId)
    {
        if (dependencies is not null)
        {
            return [.. dependencies];
        }

        if (legacyPredecessorTaskId.HasValue)
        {
            return [new ScheduleTaskDependencyInput(legacyPredecessorTaskId.Value, "FS", 0, false, true)];
        }

        return [];
    }

    private static List<ScheduleTaskDependency> BuildDependencies(
        Guid tenantId,
        Guid taskId,
        IReadOnlyList<ScheduleTaskDependencyInput> inputs)
    {
        var seenPredecessors = new HashSet<Guid>();
        var list = new List<ScheduleTaskDependency>(inputs.Count);

        foreach (var input in inputs)
        {
            if (!seenPredecessors.Add(input.PredecessorTaskId))
            {
                throw new ArgumentException("No se pueden registrar dependencias duplicadas hacia la misma tarea predecesora.");
            }

            var depType = ScheduleEnumConversions.ParseDependencyType(input.DependencyType);
            list.Add(ScheduleTaskDependency.Create(
                tenantId,
                taskId,
                input.PredecessorTaskId,
                depType,
                input.LagDays,
                input.IsFromTemplate,
                input.IsManualOverride));
        }

        return list;
    }

    private static string? ValidateBudgetLinkBelongsToVersion(
        BudgetVersion version,
        Guid? chapterId,
        Guid? subChapterId,
        Guid? itemId)
    {
        var linkCount = (chapterId.HasValue ? 1 : 0)
            + (subChapterId.HasValue ? 1 : 0)
            + (itemId.HasValue ? 1 : 0);

        if (linkCount > 1)
        {
            return "Una tarea solo puede vincularse a un único nivel del presupuesto (Rubro, Subrubro o Ítem).";
        }

        if (chapterId.HasValue && !version.Chapters.Any(c => c.Id == chapterId.Value))
        {
            return "El rubro vinculado no pertenece a la versión seleccionada.";
        }

        if (subChapterId.HasValue && !version.Chapters.SelectMany(c => c.SubChapters).Any(s => s.Id == subChapterId.Value))
        {
            return "El subrubro vinculado no pertenece a la versión seleccionada.";
        }

        if (itemId.HasValue && !version.Chapters.SelectMany(c => c.SubChapters).SelectMany(s => s.Items).Any(i => i.Id == itemId.Value))
        {
            return "El ítem vinculado no pertenece a la versión seleccionada.";
        }

        return null;
    }

    private static GanttChartDto BuildGanttDto(
        BudgetVersion version,
        IReadOnlyList<ScheduleTask> tasks,
        IReadOnlyList<ScheduleTaskDependency> dependencies,
        IReadOnlyList<ProjectWorkHoliday> holidays,
        IReadOnlyList<WorkCertificate> certificates,
        decimal laborCostDeltaBase,
        decimal laborCostDeltaSecondary,
        int durationDeltaWorkingDays)
    {
        var tree = BudgetCalculationEngine.Calculate(version);

        var certifiedQtyByItem = certificates
            .Where(c => c.Status == WorkCertificateStatus.Issued)
            .SelectMany(c => c.Lines)
            .GroupBy(l => l.ProjectItemId)
            .ToDictionary(
                g => g.Key,
                g => MoneyRounding.RoundCurrency(g.Sum(l => l.CurrentPeriodQuantity)));

        var chapterMap = tree.Chapters.ToDictionary(c => c.ChapterId);
        var subChapterMap = tree.Chapters.SelectMany(c => c.SubChapters).ToDictionary(s => s.SubChapterId);
        var itemMap = tree.Chapters.SelectMany(c => c.SubChapters).SelectMany(s => s.Items).ToDictionary(i => i.ItemId);
        var entityItemsById = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .ToDictionary(i => i.Id);

        var budgetLinks = new List<BudgetLinkOptionDto>();
        foreach (var ch in tree.Chapters)
        {
            budgetLinks.Add(new BudgetLinkOptionDto(
                "CHAPTER",
                ch.ChapterId,
                ch.Code,
                ch.Name,
                ch.ChapterDirectTotal,
                ch.ChapterDirectTotalSecondary));

            foreach (var sub in ch.SubChapters)
            {
                budgetLinks.Add(new BudgetLinkOptionDto(
                    "SUBCHAPTER",
                    sub.SubChapterId,
                    sub.Code,
                    sub.Name,
                    sub.SubChapterDirectTotal,
                    sub.SubChapterDirectTotalSecondary));

                foreach (var item in sub.Items)
                {
                    budgetLinks.Add(new BudgetLinkOptionDto(
                        "ITEM",
                        item.ItemId,
                        item.Code,
                        item.Name,
                        item.ItemDirectTotal,
                        item.ItemDirectTotalSecondary));
                }
            }
        }

        var codeById = tasks.ToDictionary(t => t.Id, t => t.TaskCode);
        var depsByTaskId = dependencies
            .GroupBy(d => d.TaskId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var summaryParentIds = tasks
            .Where(t => t.ParentSummaryTaskId.HasValue)
            .Select(t => t.ParentSummaryTaskId!.Value)
            .ToHashSet();

        var orderedTasks = tasks
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.StartDate)
            .ThenBy(t => t.TaskCode, StringComparer.Ordinal)
            .ToList();

        var histogramDtos = new List<DailyWorkforcePointDto>();
        var criticalCodes = new List<string>();
        var totalRoundingRemainder = 0.000000m;
        var totalWorkingDays = 0;

        if (orderedTasks.Count > 0)
        {
            var calStart = version.ProjectStartDate ?? orderedTasks.Min(t => t.StartDate);
            var calendar = new WorkCalendar(calStart, version.IncludeSaturdays, holidays.Select(h => h.HolidayDate));
            var cpmInputs = orderedTasks.Select(t =>
            {
                var trade = t.ProjectItemId.HasValue && entityItemsById.TryGetValue(t.ProjectItemId.Value, out var entityItem)
                    ? entityItem.LaborTrade
                    : LaborTradeCatalog.DefaultCode;

                var scheduledDur = t.ScheduledDurationDays > 0 || t.RawDurationDays > 0m
                    ? t.ScheduledDurationDays
                    : Math.Max(0, t.DurationDays);

                return new CpmTaskInput(
                    t.Id,
                    t.TaskCode,
                    t.TaskLevel,
                    t.ParentSummaryTaskId,
                    scheduledDur,
                    t.RawDurationDays,
                    t.RoundingRemainderDays,
                    t.AssignedOfficials,
                    t.AssignedHelpers,
                    trade,
                    t.IsManualDateOverride,
                    t.StartDate,
                    t.EndDate);
            }).ToList();

            var cpmDeps = dependencies.Select(d => new CpmDependencyInput(
                d.TaskId,
                d.PredecessorTaskId,
                d.DependencyType,
                d.LagDays)).ToList();

            var cpmSnapshot = CriticalPathScheduler.Calculate(cpmInputs, cpmDeps, calendar);
            totalWorkingDays = cpmSnapshot.ProjectDurationWorkDays;
            criticalCodes = [.. cpmSnapshot.CriticalPathTaskCodes];
            totalRoundingRemainder = cpmSnapshot.TotalRoundingRemainderDays;
            histogramDtos = cpmSnapshot.DailyWorkforceHistogram
                .Select(p => new DailyWorkforcePointDto(
                    p.Date,
                    p.TotalOfficials,
                    p.TotalHelpers,
                    p.TotalWorkers,
                    p.ByTrade.Select(tr => new DailyTradeWorkforceDto(
                        tr.LaborTrade,
                        tr.Officials,
                        tr.Helpers,
                        tr.TotalWorkers)).ToList()))
                .ToList();
        }

        var taskDtos = new List<ScheduleTaskDto>(orderedTasks.Count);
        var scheduledPrimaryTotal = 0.0000m;

        foreach (var task in orderedTasks)
        {
            string? level = null;
            string? code = null;
            string? name = null;
            decimal amountPrimary = 0.0000m;
            decimal amountSecondary = 0.0000m;
            decimal certifiedProgress = 0.0000m;
            var isOverSaturated = false;
            var isCrewImbalanced = false;
            string? laborTrade = null;
            var defaultOfficials = 0;
            var defaultHelpers = 0;
            var recommendedMaxCrews = 0;
            var technicalLagDays = 0;
            var officialHoursPerUnit = 0.000000m;
            var helperHoursPerUnit = 0.000000m;
            var laborConditioningFactor = CatalogItem.DefaultLaborConditioningFactor;
            var productivitySourceReference = string.Empty;
            var itemQuantity = 0.0000m;
            var itemUnit = string.Empty;

            if (task.ProjectItemId.HasValue && itemMap.TryGetValue(task.ProjectItemId.Value, out var itemNode))
            {
                level = "ITEM";
                code = itemNode.Code;
                name = itemNode.Name;
                amountPrimary = itemNode.ItemDirectTotal;
                amountSecondary = itemNode.ItemDirectTotalSecondary;

                var certQty = certifiedQtyByItem.GetValueOrDefault(itemNode.ItemId, 0m);
                certifiedProgress = itemNode.TakeoffQuantity > 0m
                    ? Math.Min(100.0000m, MoneyRounding.RoundPercentage((certQty / itemNode.TakeoffQuantity) * 100m))
                    : 0.0000m;

                if (entityItemsById.TryGetValue(task.ProjectItemId.Value, out var entityItem))
                {
                    laborTrade = entityItem.LaborTrade;
                    defaultOfficials = entityItem.DefaultOfficials;
                    defaultHelpers = entityItem.DefaultHelpers;
                    recommendedMaxCrews = entityItem.RecommendedMaxCrews;
                    technicalLagDays = entityItem.TechnicalLagDays;
                    officialHoursPerUnit = entityItem.OfficialHoursPerUnit;
                    helperHoursPerUnit = entityItem.HelperHoursPerUnit;
                    laborConditioningFactor = entityItem.LaborConditioningFactor;
                    productivitySourceReference = entityItem.ProductivitySourceReference;
                    itemQuantity = entityItem.Quantity;
                    itemUnit = entityItem.Unit;

                    if ((entityItem.OfficialHoursPerUnit > 0m || entityItem.HelperHoursPerUnit > 0m)
                        && (task.AssignedOfficials > 0 || task.AssignedHelpers > 0)
                        && (entityItem.OfficialHoursPerUnit == 0m || task.AssignedOfficials >= 1)
                        && (entityItem.HelperHoursPerUnit == 0m || task.AssignedHelpers >= 1))
                    {
                        var calc = LaborDurationCalculator.Calculate(new LaborDurationInput(
                            entityItem.Quantity,
                            entityItem.OfficialHoursPerUnit,
                            entityItem.HelperHoursPerUnit,
                            entityItem.LaborConditioningFactor,
                            task.AssignedOfficials,
                            task.AssignedHelpers,
                            version.WorkdayHours,
                            entityItem.DefaultOfficials,
                            entityItem.DefaultHelpers,
                            entityItem.RecommendedMaxCrews));
                        isOverSaturated = calc.IsOverSaturated;
                        isCrewImbalanced = calc.IsCrewImbalanced;
                    }
                }
            }
            else if (task.ProjectSubChapterId.HasValue && subChapterMap.TryGetValue(task.ProjectSubChapterId.Value, out var subNode))
            {
                level = "SUBCHAPTER";
                code = subNode.Code;
                name = subNode.Name;
                amountPrimary = subNode.SubChapterDirectTotal;
                amountSecondary = subNode.SubChapterDirectTotalSecondary;
                certifiedProgress = ComputeWeightedCertifiedProgress(subNode.Items, certifiedQtyByItem);
            }
            else if (task.ProjectChapterId.HasValue && chapterMap.TryGetValue(task.ProjectChapterId.Value, out var chNode))
            {
                level = "CHAPTER";
                code = chNode.Code;
                name = chNode.Name;
                amountPrimary = chNode.ChapterDirectTotal;
                amountSecondary = chNode.ChapterDirectTotalSecondary;
                var allChapterItems = chNode.SubChapters.SelectMany(s => s.Items).ToList();
                certifiedProgress = ComputeWeightedCertifiedProgress(allChapterItems, certifiedQtyByItem);
            }

            if (!summaryParentIds.Contains(task.Id))
            {
                scheduledPrimaryTotal = MoneyRounding.RoundCurrency(scheduledPrimaryTotal + amountPrimary);
            }

            var effectiveProgress = certifiedProgress > 0m ? certifiedProgress : task.ProgressPercent;

            var taskDepDtos = depsByTaskId.TryGetValue(task.Id, out var taskDeps)
                ? taskDeps.Select(d => new ScheduleTaskDependencyDto(
                    d.Id,
                    d.TaskId,
                    d.PredecessorTaskId,
                    codeById.GetValueOrDefault(d.PredecessorTaskId, string.Empty),
                    d.DependencyType.ToCode(),
                    d.LagDays,
                    d.IsFromTemplate,
                    d.IsManualOverride)).ToList()
                : [];

            var primaryDep = taskDepDtos.FirstOrDefault();

            taskDtos.Add(new ScheduleTaskDto(
                task.Id,
                task.TaskCode,
                task.Name,
                task.StartDate,
                task.EndDate,
                task.DurationDays,
                task.ProgressPercent,
                certifiedProgress,
                effectiveProgress,
                task.ProjectChapterId,
                task.ProjectSubChapterId,
                task.ProjectItemId,
                level,
                code,
                name,
                amountPrimary,
                amountSecondary,
                primaryDep?.PredecessorTaskId,
                primaryDep?.PredecessorTaskCode,
                task.SortOrder,
                task.TaskLevel.ToCode(),
                task.ParentSummaryTaskId,
                task.AssignedOfficials,
                task.AssignedHelpers,
                task.RawDurationDays,
                task.ScheduledDurationDays,
                task.RoundingRemainderDays,
                task.EarlyStartWorkDay,
                task.EarlyFinishWorkDay,
                task.LateStartWorkDay,
                task.LateFinishWorkDay,
                task.TotalFloatDays,
                task.FreeFloatDays,
                task.IsCritical,
                task.IsManualDateOverride,
                isOverSaturated,
                isCrewImbalanced,
                taskDepDtos,
                0.0000m,
                0.0000m,
                laborTrade,
                defaultOfficials,
                defaultHelpers,
                recommendedMaxCrews,
                technicalLagDays,
                officialHoursPerUnit,
                helperHoursPerUnit,
                laborConditioningFactor,
                productivitySourceReference,
                itemQuantity,
                itemUnit));
        }

        DateOnly? minStart = orderedTasks.Count > 0 ? orderedTasks.Min(t => t.StartDate) : version.ProjectStartDate;
        DateOnly? maxEnd = orderedTasks.Count > 0 ? orderedTasks.Max(t => t.EndDate) : null;
        var totalCalendarDays = minStart.HasValue && maxEnd.HasValue
            ? (maxEnd.Value.DayNumber - minStart.Value.DayNumber) + 1
            : 0;

        var holidayDtos = holidays
            .Select(h => new ProjectWorkHolidayDto(h.Id, h.ProjectId, h.HolidayDate, h.Description))
            .ToList();

        var peakOfficials = histogramDtos.Count > 0 ? histogramDtos.Max(p => p.TotalOfficials) : 0;
        var peakHelpers = histogramDtos.Count > 0 ? histogramDtos.Max(p => p.TotalHelpers) : 0;
        var overSaturatedCount = taskDtos.Count(t => t.IsOverSaturated);
        var imbalancedCount = taskDtos.Count(t => t.IsCrewImbalanced);

        return new GanttChartDto(
            tree.ProjectId,
            tree.BudgetVersionId,
            tree.VersionCode,
            tree.BaseCurrencyCode,
            tree.SecondaryCurrencyCode,
            tree.TotalPrimaryCurrency,
            scheduledPrimaryTotal,
            minStart,
            maxEnd,
            totalCalendarDays,
            taskDtos,
            budgetLinks,
            version.WorkdayHours,
            version.IncludeSaturdays,
            holidayDtos,
            criticalCodes,
            histogramDtos,
            laborCostDeltaBase,
            laborCostDeltaSecondary,
            totalWorkingDays,
            totalCalendarDays,
            totalRoundingRemainder,
            criticalCodes.Count,
            peakOfficials,
            peakHelpers,
            overSaturatedCount,
            imbalancedCount,
            durationDeltaWorkingDays);
    }

    private static decimal ComputeWeightedCertifiedProgress(
        IReadOnlyList<CalculatedItem> items,
        Dictionary<Guid, decimal> certifiedQtyByItem)
    {
        var totalBudget = MoneyRounding.RoundCurrency(items.Sum(i => i.ItemDirectTotal));
        if (totalBudget <= 0m)
        {
            return 0.0000m;
        }

        var certifiedAmount = 0.0000m;
        foreach (var item in items)
        {
            var certQty = certifiedQtyByItem.GetValueOrDefault(item.ItemId, 0m);
            if (certQty <= 0m)
            {
                continue;
            }

            var cappedQty = item.TakeoffQuantity > 0m ? Math.Min(certQty, item.TakeoffQuantity) : certQty;
            certifiedAmount = MoneyRounding.RoundCurrency(
                certifiedAmount + MoneyRounding.RoundCurrency(cappedQty * item.ItemDirectUnitCost));
        }

        return Math.Min(100.0000m, MoneyRounding.RoundPercentage((certifiedAmount / totalBudget) * 100m));
    }
}

using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class ScheduleTaskDependency : ITenantScopedEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid TaskId { get; private set; }
    public ScheduleTask? Task { get; private set; }
    public Guid PredecessorTaskId { get; private set; }
    public ScheduleTask? PredecessorTask { get; private set; }
    public ScheduleDependencyType DependencyType { get; private set; } = ScheduleDependencyType.FS;
    public int LagDays { get; private set; }
    public bool IsFromTemplate { get; private set; }
    public bool IsManualOverride { get; private set; }

    private ScheduleTaskDependency()
    {
    }

    public static ScheduleTaskDependency Create(
        Guid tenantId,
        Guid taskId,
        Guid predecessorTaskId,
        ScheduleDependencyType dependencyType = ScheduleDependencyType.FS,
        int lagDays = 0,
        bool isFromTemplate = false,
        bool isManualOverride = false)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (taskId == Guid.Empty)
        {
            throw new ArgumentException("La tarea dependiente es obligatoria.", nameof(taskId));
        }

        if (predecessorTaskId == Guid.Empty)
        {
            throw new ArgumentException("La tarea predecesora es obligatoria.", nameof(predecessorTaskId));
        }

        if (taskId == predecessorTaskId)
        {
            throw new ArgumentException("Una tarea no puede depender de sí misma.", nameof(predecessorTaskId));
        }

        return new ScheduleTaskDependency
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TaskId = taskId,
            PredecessorTaskId = predecessorTaskId,
            DependencyType = dependencyType,
            LagDays = lagDays,
            IsFromTemplate = isFromTemplate,
            IsManualOverride = isManualOverride
        };
    }
}

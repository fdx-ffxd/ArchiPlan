using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Planning;

public sealed record CatalogPrecedenceMetadata(
    IReadOnlyDictionary<Guid, (Guid TemplateId, string CatalogChapterCode)> ChapterSources,
    IReadOnlyDictionary<Guid, (Guid TemplateId, string CatalogItemCode)> ItemSources,
    IReadOnlyList<CatalogChapterDependency> ChapterDependencies,
    IReadOnlyList<CatalogItemDependency> ItemDependencies);

public interface IScheduleRepository
{
    Task<IReadOnlyList<ScheduleTask>> GetTasksByVersionAsync(
        Guid projectId,
        Guid budgetVersionId,
        CancellationToken cancellationToken);

    Task<ScheduleTask?> GetTaskByIdAsync(
        Guid projectId,
        Guid budgetVersionId,
        Guid taskId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ScheduleTaskDependency>> GetDependenciesByVersionAsync(
        Guid projectId,
        Guid budgetVersionId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProjectWorkHoliday>> GetHolidaysByProjectAsync(
        Guid projectId,
        CancellationToken cancellationToken);

    Task<ProjectWorkHoliday?> GetHolidayByIdAsync(
        Guid projectId,
        Guid holidayId,
        CancellationToken cancellationToken);

    Task<CatalogPrecedenceMetadata> GetCatalogPrecedenceMetadataAsync(
        IEnumerable<Guid> sourceCatalogChapterIds,
        IEnumerable<Guid> sourceCatalogItemIds,
        CancellationToken cancellationToken);

    Task AddTaskAsync(ScheduleTask task, CancellationToken cancellationToken);
    Task AddTasksAsync(IEnumerable<ScheduleTask> tasks, CancellationToken cancellationToken);
    void RemoveTask(ScheduleTask task);
    void RemoveTasks(IEnumerable<ScheduleTask> tasks);
    Task AddDependenciesAsync(IEnumerable<ScheduleTaskDependency> dependencies, CancellationToken cancellationToken);
    void RemoveDependencies(IEnumerable<ScheduleTaskDependency> dependencies);
    Task AddHolidayAsync(ProjectWorkHoliday holiday, CancellationToken cancellationToken);
    Task AddHolidaysAsync(IEnumerable<ProjectWorkHoliday> holidays, CancellationToken cancellationToken);
    void RemoveHoliday(ProjectWorkHoliday holiday);
    void RemoveHolidays(IEnumerable<ProjectWorkHoliday> holidays);
    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
}

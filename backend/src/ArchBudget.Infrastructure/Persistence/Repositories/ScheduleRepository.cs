using ArchBudget.Application.Planning;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Repositories;

internal sealed class ScheduleRepository : IScheduleRepository
{
    private readonly ArchBudgetDbContext _dbContext;

    public ScheduleRepository(ArchBudgetDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<ScheduleTask>> GetTasksByVersionAsync(
        Guid projectId,
        Guid budgetVersionId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.ScheduleTasks
            .Include(t => t.Dependencies)
            .Where(t => t.ProjectId == projectId && t.BudgetVersionId == budgetVersionId)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.StartDate)
            .ThenBy(t => t.TaskCode)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<ScheduleTask?> GetTaskByIdAsync(
        Guid projectId,
        Guid budgetVersionId,
        Guid taskId,
        CancellationToken cancellationToken)
    {
        return _dbContext.ScheduleTasks
            .Include(t => t.Dependencies)
            .FirstOrDefaultAsync(
                t => t.ProjectId == projectId
                    && t.BudgetVersionId == budgetVersionId
                    && t.Id == taskId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<ScheduleTaskDependency>> GetDependenciesByVersionAsync(
        Guid projectId,
        Guid budgetVersionId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.ScheduleTaskDependencies
            .Where(d => _dbContext.ScheduleTasks.Any(
                t => t.Id == d.TaskId
                    && t.ProjectId == projectId
                    && t.BudgetVersionId == budgetVersionId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ProjectWorkHoliday>> GetHolidaysByProjectAsync(
        Guid projectId,
        CancellationToken cancellationToken)
    {
        return await _dbContext.ProjectWorkHolidays
            .Where(h => h.ProjectId == projectId)
            .OrderBy(h => h.HolidayDate)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<ProjectWorkHoliday?> GetHolidayByIdAsync(
        Guid projectId,
        Guid holidayId,
        CancellationToken cancellationToken)
    {
        return _dbContext.ProjectWorkHolidays
            .FirstOrDefaultAsync(
                h => h.ProjectId == projectId && h.Id == holidayId,
                cancellationToken);
    }

    public async Task<CatalogPrecedenceMetadata> GetCatalogPrecedenceMetadataAsync(
        IEnumerable<Guid> sourceCatalogChapterIds,
        IEnumerable<Guid> sourceCatalogItemIds,
        CancellationToken cancellationToken)
    {
        var chapterIdList = sourceCatalogChapterIds.Distinct().ToList();
        var itemIdList = sourceCatalogItemIds.Distinct().ToList();

        var chapterSources = new Dictionary<Guid, (Guid TemplateId, string CatalogChapterCode)>();
        var itemSources = new Dictionary<Guid, (Guid TemplateId, string CatalogItemCode)>();
        var templateIds = new HashSet<Guid>();

        if (chapterIdList.Count > 0)
        {
            var chapterRows = await _dbContext.CatalogChapters
                .AsNoTracking()
                .Where(c => chapterIdList.Contains(c.Id))
                .Select(c => new { c.Id, c.TemplateId, c.Code })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var row in chapterRows)
            {
                chapterSources[row.Id] = (row.TemplateId, row.Code);
                templateIds.Add(row.TemplateId);
            }
        }

        if (itemIdList.Count > 0)
        {
            var itemRows = await _dbContext.CatalogItems
                .AsNoTracking()
                .Where(i => itemIdList.Contains(i.Id))
                .Select(i => new { i.Id, i.Code, i.SubChapter!.Chapter!.TemplateId })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var row in itemRows)
            {
                itemSources[row.Id] = (row.TemplateId, row.Code);
                templateIds.Add(row.TemplateId);
            }
        }

        if (templateIds.Count == 0)
        {
            return new CatalogPrecedenceMetadata(chapterSources, itemSources, [], []);
        }

        var templateIdList = templateIds.ToList();

        var chapterDependencies = await _dbContext.CatalogChapterDependencies
            .AsNoTracking()
            .Where(d => templateIdList.Contains(d.TemplateId))
            .OrderBy(d => d.ChapterCode)
            .ThenBy(d => d.PredecessorChapterCode)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var itemDependencies = await _dbContext.CatalogItemDependencies
            .AsNoTracking()
            .Where(d => templateIdList.Contains(d.TemplateId))
            .OrderBy(d => d.ItemCode)
            .ThenBy(d => d.PredecessorItemCode)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new CatalogPrecedenceMetadata(
            chapterSources,
            itemSources,
            chapterDependencies,
            itemDependencies);
    }

    public Task AddTaskAsync(ScheduleTask task, CancellationToken cancellationToken)
    {
        return _dbContext.ScheduleTasks.AddAsync(task, cancellationToken).AsTask();
    }

    public Task AddTasksAsync(IEnumerable<ScheduleTask> tasks, CancellationToken cancellationToken)
    {
        return _dbContext.ScheduleTasks.AddRangeAsync(tasks, cancellationToken);
    }

    public void RemoveTask(ScheduleTask task)
    {
        _dbContext.ScheduleTasks.Remove(task);
    }

    public void RemoveTasks(IEnumerable<ScheduleTask> tasks)
    {
        _dbContext.ScheduleTasks.RemoveRange(tasks);
    }

    public Task AddDependenciesAsync(IEnumerable<ScheduleTaskDependency> dependencies, CancellationToken cancellationToken)
    {
        return _dbContext.ScheduleTaskDependencies.AddRangeAsync(dependencies, cancellationToken);
    }

    public void RemoveDependencies(IEnumerable<ScheduleTaskDependency> dependencies)
    {
        _dbContext.ScheduleTaskDependencies.RemoveRange(dependencies);
    }

    public Task AddHolidayAsync(ProjectWorkHoliday holiday, CancellationToken cancellationToken)
    {
        return _dbContext.ProjectWorkHolidays.AddAsync(holiday, cancellationToken).AsTask();
    }

    public Task AddHolidaysAsync(IEnumerable<ProjectWorkHoliday> holidays, CancellationToken cancellationToken)
    {
        return _dbContext.ProjectWorkHolidays.AddRangeAsync(holidays, cancellationToken);
    }

    public void RemoveHoliday(ProjectWorkHoliday holiday)
    {
        _dbContext.ProjectWorkHolidays.Remove(holiday);
    }

    public void RemoveHolidays(IEnumerable<ProjectWorkHoliday> holidays)
    {
        _dbContext.ProjectWorkHolidays.RemoveRange(holidays);
    }

    public Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken)
    {
        return _dbContext.AuditLogs.AddAsync(auditLog, cancellationToken).AsTask();
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_dbContext.Database.CurrentTransaction is not null)
        {
            await action(cancellationToken).ConfigureAwait(false);
            return;
        }

        await using var transaction = await _dbContext.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }
}

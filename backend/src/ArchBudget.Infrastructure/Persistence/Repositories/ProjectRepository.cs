using ArchBudget.Application.Projects;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Repositories;

public sealed class ProjectRepository(ArchBudgetDbContext dbContext) : IProjectRepository
{
    public async Task<IReadOnlyList<Project>> GetProjectsWithVersionsAsync(CancellationToken cancellationToken) =>
        await dbContext.Projects
            .AsNoTracking()
            .Include(p => p.Versions)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<string>> GetProjectCodesForYearAsync(int year, CancellationToken cancellationToken)
    {
        var prefix = $"PRY-{year:D4}-";
        return await dbContext.Projects
            .Where(p => p.Code.StartsWith(prefix))
            .Select(p => p.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<Project?> GetProjectWithVersionsAsync(Guid projectId, CancellationToken cancellationToken) =>
        dbContext.Projects
            .AsSplitQuery()
            .Include(p => p.Versions)
            .SingleOrDefaultAsync(p => p.Id == projectId, cancellationToken);

    public Task<BudgetVersion?> GetVersionWithTreeAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken) =>
        dbContext.BudgetVersions
            .AsSplitQuery()
            .Include(v => v.Chapters)
            .ThenInclude(c => c.SubChapters)
            .ThenInclude(s => s.Items)
            .ThenInclude(i => i.Resources)
            .Include(v => v.IndirectCostItems)
            .Include(v => v.ProfessionalFeeConfig)
            .SingleOrDefaultAsync(v => v.ProjectId == projectId && v.Id == versionId, cancellationToken);

    public async Task AddProjectAsync(Project project, CancellationToken cancellationToken) =>
        await dbContext.Projects.AddAsync(project, cancellationToken).ConfigureAwait(false);

    public async Task AddBudgetVersionAsync(BudgetVersion version, CancellationToken cancellationToken) =>
        await dbContext.BudgetVersions.AddAsync(version, cancellationToken).ConfigureAwait(false);

    public async Task AddProjectChaptersAsync(
        IEnumerable<ProjectChapter> chapters,
        CancellationToken cancellationToken) =>
        await dbContext.ProjectChapters.AddRangeAsync(chapters, cancellationToken).ConfigureAwait(false);

    public async Task AddProjectSubChaptersAsync(
        IEnumerable<ProjectSubChapter> subChapters,
        CancellationToken cancellationToken) =>
        await dbContext.ProjectSubChapters.AddRangeAsync(subChapters, cancellationToken).ConfigureAwait(false);

    public async Task AddProjectItemsAsync(
        IEnumerable<ProjectItem> items,
        CancellationToken cancellationToken) =>
        await dbContext.ProjectItems.AddRangeAsync(items, cancellationToken).ConfigureAwait(false);

    public async Task AddProjectItemResourcesAsync(
        IEnumerable<ProjectItemResource> resources,
        CancellationToken cancellationToken) =>
        await dbContext.ProjectItemResources.AddRangeAsync(resources, cancellationToken).ConfigureAwait(false);

    public async Task AddIndirectCostItemsAsync(
        IEnumerable<IndirectCostItem> items,
        CancellationToken cancellationToken) =>
        await dbContext.IndirectCostItems.AddRangeAsync(items, cancellationToken).ConfigureAwait(false);

    public void RemoveIndirectCostItem(IndirectCostItem item) =>
        dbContext.IndirectCostItems.Remove(item);

    public async Task AddProfessionalFeeConfigAsync(
        ProfessionalFeeConfig config,
        CancellationToken cancellationToken) =>
        await dbContext.ProfessionalFeeConfigs.AddAsync(config, cancellationToken).ConfigureAwait(false);

    public void RemoveProjectChapter(ProjectChapter chapter) =>
        dbContext.ProjectChapters.Remove(chapter);

    public void RemoveProjectSubChapter(ProjectSubChapter subChapter) =>
        dbContext.ProjectSubChapters.Remove(subChapter);

    public void RemoveProjectItem(ProjectItem item) =>
        dbContext.ProjectItems.Remove(item);

    public void RemoveProjectItemResource(ProjectItemResource resource) =>
        dbContext.ProjectItemResources.Remove(resource);

    public async Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
        await dbContext.AuditLogs.AddAsync(auditLog, cancellationToken).ConfigureAwait(false);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken)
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

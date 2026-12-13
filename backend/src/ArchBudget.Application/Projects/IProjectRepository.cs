using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Projects;

public interface IProjectRepository
{
    Task<IReadOnlyList<Project>> GetProjectsWithVersionsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetProjectCodesForYearAsync(int year, CancellationToken cancellationToken);
    Task<Project?> GetProjectWithVersionsAsync(Guid projectId, CancellationToken cancellationToken);
    Task<BudgetVersion?> GetVersionWithTreeAsync(Guid projectId, Guid versionId, CancellationToken cancellationToken);
    Task AddProjectAsync(Project project, CancellationToken cancellationToken);
    Task AddBudgetVersionAsync(BudgetVersion version, CancellationToken cancellationToken);
    Task AddProjectChaptersAsync(IEnumerable<ProjectChapter> chapters, CancellationToken cancellationToken);
    Task AddProjectSubChaptersAsync(IEnumerable<ProjectSubChapter> subChapters, CancellationToken cancellationToken);
    Task AddProjectItemsAsync(IEnumerable<ProjectItem> items, CancellationToken cancellationToken);
    Task AddProjectItemResourcesAsync(IEnumerable<ProjectItemResource> resources, CancellationToken cancellationToken);
    Task AddIndirectCostItemsAsync(IEnumerable<IndirectCostItem> items, CancellationToken cancellationToken);
    void RemoveIndirectCostItem(IndirectCostItem item);
    Task AddProfessionalFeeConfigAsync(ProfessionalFeeConfig config, CancellationToken cancellationToken);
    void RemoveProjectChapter(ProjectChapter chapter);
    void RemoveProjectSubChapter(ProjectSubChapter subChapter);
    void RemoveProjectItem(ProjectItem item);
    void RemoveProjectItemResource(ProjectItemResource resource);
    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
}

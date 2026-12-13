using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public sealed class CatalogChapterDependency : IGlobalOrTenantEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid TemplateId { get; private set; }
    public CatalogTemplate? Template { get; private set; }
    public string ChapterCode { get; private set; } = string.Empty;
    public string PredecessorChapterCode { get; private set; } = string.Empty;
    public ScheduleDependencyType DependencyType { get; private set; } = ScheduleDependencyType.FS;
    public int LagDays { get; private set; }
    public string Reason { get; private set; } = string.Empty;

    private CatalogChapterDependency()
    {
    }

    public static CatalogChapterDependency Create(
        Guid? tenantId,
        Guid templateId,
        string chapterCode,
        string predecessorChapterCode,
        ScheduleDependencyType dependencyType,
        int lagDays,
        string? reason = null)
    {
        if (templateId == Guid.Empty)
        {
            throw new ArgumentException("La plantilla de catálogo es obligatoria.", nameof(templateId));
        }

        var validChapter = AlphanumericCode.Create(chapterCode, AlphanumericCodeLevel.Category).Value;
        var validPredecessor = AlphanumericCode.Create(predecessorChapterCode, AlphanumericCodeLevel.Category).Value;

        if (string.Equals(validChapter, validPredecessor, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"El rubro '{validChapter}' no puede depender de sí mismo.",
                nameof(predecessorChapterCode));
        }

        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length > 500)
        {
            throw new ArgumentException("La justificación de dependencia no puede superar los 500 caracteres.", nameof(reason));
        }

        return new CatalogChapterDependency
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TemplateId = templateId,
            ChapterCode = validChapter,
            PredecessorChapterCode = validPredecessor,
            DependencyType = dependencyType,
            LagDays = lagDays,
            Reason = trimmedReason
        };
    }

    public void Update(ScheduleDependencyType dependencyType, int lagDays, string? reason = null)
    {
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length > 500)
        {
            throw new ArgumentException("La justificación de dependencia no puede superar los 500 caracteres.", nameof(reason));
        }

        DependencyType = dependencyType;
        LagDays = lagDays;
        Reason = trimmedReason;
    }
}

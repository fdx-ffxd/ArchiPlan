using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Seeding;

public sealed class CatalogPresetSeeder(ArchBudgetDbContext dbContext)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        var documents = CatalogStructureJsonLoader.LoadAll();

        var existingGlobalTemplates = await dbContext.CatalogTemplates
            .IgnoreQueryFilters()
            .Where(t => t.TenantId == null)
            .Include(t => t.Chapters)
            .ThenInclude(c => c.SubChapters)
            .ThenInclude(s => s.Items)
            .ToDictionaryAsync(t => t.Code, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        var existingGlobalChapterDeps = await dbContext.CatalogChapterDependencies
            .IgnoreQueryFilters()
            .Where(d => d.TenantId == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var existingGlobalItemDeps = await dbContext.CatalogItemDependencies
            .IgnoreQueryFilters()
            .Where(d => d.TenantId == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var chapterDepsByKey = existingGlobalChapterDeps.ToDictionary(
            d => (d.TemplateId, d.ChapterCode, d.PredecessorChapterCode));

        var itemDepsByKey = existingGlobalItemDeps.ToDictionary(
            d => (d.TemplateId, d.ItemCode, d.PredecessorItemCode));

        foreach (var document in documents)
        {
            var templateData = document.Template;
            if (!existingGlobalTemplates.TryGetValue(templateData.Code, out var template))
            {
                template = CatalogTemplate.Create(
                    tenantId: null,
                    templateData.Typology,
                    templateData.Code,
                    templateData.Name,
                    templateData.Description,
                    isSystemPreset: true,
                    nowUtc);
                await dbContext.CatalogTemplates.AddAsync(template, cancellationToken).ConfigureAwait(false);
                existingGlobalTemplates[template.Code] = template;
            }
            else if (!string.Equals(template.Name, templateData.Name, StringComparison.Ordinal)
                || !string.Equals(template.Description, templateData.Description, StringComparison.Ordinal))
            {
                template.Update(templateData.Name, templateData.Description, nowUtc);
            }

            var chaptersByCode = template.Chapters.ToDictionary(c => c.Code, StringComparer.Ordinal);

            foreach (var chData in document.Chapters)
            {
                if (!chaptersByCode.TryGetValue(chData.Code, out var chapter))
                {
                    chapter = CatalogChapter.Create(
                        tenantId: null,
                        template.Id,
                        chData.Code,
                        chData.Name,
                        chData.Description,
                        chData.SortOrder);
                    await dbContext.CatalogChapters.AddAsync(chapter, cancellationToken).ConfigureAwait(false);
                    chaptersByCode[chapter.Code] = chapter;
                }
                else if (!string.Equals(chapter.Name, chData.Name, StringComparison.Ordinal)
                    || !string.Equals(chapter.Description, chData.Description, StringComparison.Ordinal)
                    || chapter.SortOrder != chData.SortOrder)
                {
                    chapter.Update(chData.Name, chData.Description, chData.SortOrder);
                }

                var subsByCode = chapter.SubChapters.ToDictionary(s => s.Code, StringComparer.Ordinal);

                foreach (var subData in chData.SubChapters)
                {
                    if (!subsByCode.TryGetValue(subData.Code, out var subChapter))
                    {
                        subChapter = CatalogSubChapter.Create(
                            tenantId: null,
                            chapter.Id,
                            chapter.Code,
                            subData.Code,
                            subData.Name,
                            subData.Description,
                            subData.SortOrder);
                        await dbContext.CatalogSubChapters.AddAsync(subChapter, cancellationToken).ConfigureAwait(false);
                        subsByCode[subChapter.Code] = subChapter;
                    }
                    else if (!string.Equals(subChapter.Name, subData.Name, StringComparison.Ordinal)
                        || !string.Equals(subChapter.Description, subData.Description, StringComparison.Ordinal)
                        || subChapter.SortOrder != subData.SortOrder)
                    {
                        subChapter.Update(subData.Name, subData.Description, subData.SortOrder);
                    }

                    var itemsByCode = subChapter.Items.ToDictionary(i => i.Code, StringComparer.Ordinal);

                    foreach (var itemData in subData.Items)
                    {
                        if (!itemsByCode.TryGetValue(itemData.Code, out var item))
                        {
                            item = CatalogItem.Create(
                                tenantId: null,
                                subChapter.Id,
                                subChapter.Code,
                                itemData.Code,
                                itemData.Name,
                                itemData.UnitOfMeasure,
                                technicalDescription: string.Empty,
                                itemData.SortOrder,
                                itemData.SourceReferenceCode,
                                itemData.LaborTrade,
                                itemData.CrewComposition,
                                itemData.StandardLaborHoursPerUnit,
                                itemData.LaborConditioningFactor,
                                itemData.LaborConditioningNotes,
                                itemData.RequiredEquipmentNotes,
                                itemData.OfficialHoursPerUnit,
                                itemData.HelperHoursPerUnit,
                                itemData.DefaultOfficials,
                                itemData.DefaultHelpers,
                                itemData.RecommendedMaxCrews,
                                itemData.TechnicalLagDays,
                                itemData.ProductivitySourceReference);
                            await dbContext.CatalogItems.AddAsync(item, cancellationToken).ConfigureAwait(false);
                            itemsByCode[item.Code] = item;
                        }
                        else
                        {
                            var hasStructuralChanges =
                                !string.Equals(item.Name, itemData.Name, StringComparison.Ordinal)
                                || !string.Equals(item.Unit, itemData.UnitOfMeasure, StringComparison.Ordinal)
                                || item.SortOrder != itemData.SortOrder
                                || !string.Equals(item.SourceReferenceCode, itemData.SourceReferenceCode, StringComparison.Ordinal)
                                || !string.Equals(item.LaborTrade, itemData.LaborTrade, StringComparison.Ordinal)
                                || !string.Equals(item.CrewComposition, itemData.CrewComposition, StringComparison.Ordinal)
                                || item.StandardLaborHoursPerUnit != itemData.StandardLaborHoursPerUnit
                                || item.LaborConditioningFactor != itemData.LaborConditioningFactor
                                || !string.Equals(item.LaborConditioningNotes, itemData.LaborConditioningNotes, StringComparison.Ordinal)
                                || !string.Equals(item.RequiredEquipmentNotes, itemData.RequiredEquipmentNotes, StringComparison.Ordinal)
                                || item.OfficialHoursPerUnit != itemData.OfficialHoursPerUnit
                                || item.HelperHoursPerUnit != itemData.HelperHoursPerUnit
                                || item.DefaultOfficials != itemData.DefaultOfficials
                                || item.DefaultHelpers != itemData.DefaultHelpers
                                || item.RecommendedMaxCrews != itemData.RecommendedMaxCrews
                                || item.TechnicalLagDays != itemData.TechnicalLagDays
                                || !string.Equals(item.ProductivitySourceReference, itemData.ProductivitySourceReference, StringComparison.Ordinal);

                            if (hasStructuralChanges)
                            {
                                // Preserve TechnicalDescription and any manually attached APU ItemResources/prices.
                                item.Update(
                                    itemData.Name,
                                    itemData.UnitOfMeasure,
                                    item.TechnicalDescription,
                                    itemData.SortOrder,
                                    itemData.SourceReferenceCode,
                                    itemData.LaborTrade,
                                    itemData.CrewComposition,
                                    itemData.StandardLaborHoursPerUnit,
                                    itemData.LaborConditioningFactor,
                                    itemData.LaborConditioningNotes,
                                    itemData.RequiredEquipmentNotes,
                                    updateSourceReferenceCode: true,
                                    itemData.OfficialHoursPerUnit,
                                    itemData.HelperHoursPerUnit,
                                    itemData.DefaultOfficials,
                                    itemData.DefaultHelpers,
                                    itemData.RecommendedMaxCrews,
                                    itemData.TechnicalLagDays,
                                    itemData.ProductivitySourceReference);
                            }
                        }
                    }
                }
            }

            // Idempotent sync of global CatalogChapterDependencies for this template
            var desiredChapterKeys = new HashSet<(Guid, string, string)>();
            foreach (var chDepData in document.ChapterDependencies)
            {
                var key = (template.Id, chDepData.ChapterCode, chDepData.PredecessorChapterCode);
                desiredChapterKeys.Add(key);

                if (!chapterDepsByKey.TryGetValue(key, out var existingDep))
                {
                    var created = CatalogChapterDependency.Create(
                        tenantId: null,
                        template.Id,
                        chDepData.ChapterCode,
                        chDepData.PredecessorChapterCode,
                        chDepData.DependencyType,
                        chDepData.LagDays,
                        chDepData.Reason);
                    await dbContext.CatalogChapterDependencies.AddAsync(created, cancellationToken).ConfigureAwait(false);
                    chapterDepsByKey[key] = created;
                }
                else if (existingDep.DependencyType != chDepData.DependencyType
                    || existingDep.LagDays != chDepData.LagDays
                    || !string.Equals(existingDep.Reason, chDepData.Reason, StringComparison.Ordinal))
                {
                    existingDep.Update(chDepData.DependencyType, chDepData.LagDays, chDepData.Reason);
                }
            }

            foreach (var stale in existingGlobalChapterDeps
                .Where(d => d.TemplateId == template.Id && !desiredChapterKeys.Contains((d.TemplateId, d.ChapterCode, d.PredecessorChapterCode))))
            {
                dbContext.CatalogChapterDependencies.Remove(stale);
            }

            // Idempotent sync of global CatalogItemDependencies for this template
            var desiredItemKeys = new HashSet<(Guid, string, string)>();
            foreach (var itemDepData in document.ItemDependencies)
            {
                var key = (template.Id, itemDepData.ItemCode, itemDepData.PredecessorItemCode);
                desiredItemKeys.Add(key);

                if (!itemDepsByKey.TryGetValue(key, out var existingDep))
                {
                    var created = CatalogItemDependency.Create(
                        tenantId: null,
                        template.Id,
                        itemDepData.ItemCode,
                        itemDepData.PredecessorItemCode,
                        itemDepData.DependencyType,
                        itemDepData.LagDays);
                    await dbContext.CatalogItemDependencies.AddAsync(created, cancellationToken).ConfigureAwait(false);
                    itemDepsByKey[key] = created;
                }
                else if (existingDep.DependencyType != itemDepData.DependencyType
                    || existingDep.LagDays != itemDepData.LagDays)
                {
                    existingDep.Update(itemDepData.DependencyType, itemDepData.LagDays);
                }
            }

            foreach (var stale in existingGlobalItemDeps
                .Where(d => d.TemplateId == template.Id && !desiredItemKeys.Contains((d.TemplateId, d.ItemCode, d.PredecessorItemCode))))
            {
                dbContext.CatalogItemDependencies.Remove(stale);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

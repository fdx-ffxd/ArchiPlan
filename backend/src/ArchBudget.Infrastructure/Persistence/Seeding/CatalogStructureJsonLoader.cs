using System.Text.Json;
using System.Text.Json.Serialization;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Infrastructure.Persistence.Seeding;

public sealed record CatalogStructureTemplateData(
    PresetTypology Typology,
    string Code,
    string Name,
    string Description);

public sealed record CatalogSchedulingDefaultsData(
    decimal WorkdayHours,
    bool IncludeSaturdays,
    string RoundingPolicy,
    bool AllowHalfDays,
    string LaborFormula);

public sealed record CatalogChapterDependencyData(
    string ChapterCode,
    string PredecessorChapterCode,
    ScheduleDependencyType DependencyType,
    int LagDays,
    string Reason);

public sealed record CatalogItemDependencyData(
    string ItemCode,
    string PredecessorItemCode,
    ScheduleDependencyType DependencyType,
    int LagDays);

public sealed record CatalogStructureItemData(
    string Code,
    string? SourceReferenceCode,
    string Name,
    string UnitOfMeasure,
    string LaborTrade,
    string CrewComposition,
    decimal StandardLaborHoursPerUnit,
    decimal LaborConditioningFactor,
    string LaborConditioningNotes,
    string RequiredEquipmentNotes,
    decimal OfficialHoursPerUnit,
    decimal HelperHoursPerUnit,
    int DefaultOfficials,
    int DefaultHelpers,
    int RecommendedMaxCrews,
    int TechnicalLagDays,
    string ProductivitySourceReference,
    int SortOrder);

public sealed record CatalogStructureSubChapterData(
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<CatalogStructureItemData> Items);

public sealed record CatalogStructureChapterData(
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<CatalogStructureSubChapterData> SubChapters);

public sealed record CatalogStructureDocumentData(
    string SchemaVersion,
    bool IncludesPrices,
    CatalogStructureTemplateData Template,
    CatalogSchedulingDefaultsData SchedulingDefaults,
    IReadOnlyList<CatalogStructureChapterData> Chapters,
    IReadOnlyList<CatalogChapterDependencyData> ChapterDependencies,
    IReadOnlyList<CatalogItemDependencyData> ItemDependencies);

public static class CatalogStructureJsonLoader
{
    public const string ExpectedSchemaVersion = "3.0-catalog-scheduling";
    public const decimal MinStructureConditioningFactor = 1.000000m;

    private static readonly string[] CanonicalDatasetFiles =
    [
        "catalog-humeda-v2.json",
        "catalog-metal-v2.json",
        "catalog-madera-v2.json",
        "catalog-paisajismo-v2.json",
        "catalog-interiorismo-v2.json"
    ];

    private static readonly HashSet<string> ForbiddenPriceProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "price",
        "prices",
        "unitPrice",
        "unit_price",
        "cost",
        "unitCost",
        "unit_cost",
        "currency",
        "currencyCode",
        "currency_code",
        "resources",
        "apu"
    };

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        NumberHandling = JsonNumberHandling.Strict
    };

    public static IReadOnlyList<CatalogStructureDocumentData> LoadAll(string? baseDirectory = null)
    {
        var dataDirectory = ResolveDataDirectory(baseDirectory);
        var loaded = new List<CatalogStructureDocumentData>(CanonicalDatasetFiles.Length);
        var seenTemplateCodes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var fileName in CanonicalDatasetFiles)
        {
            var fullPath = Path.Combine(dataDirectory, fileName);
            if (!File.Exists(fullPath))
            {
                throw new InvalidOperationException(
                    $"No se encontró el dataset estructural obligatorio '{fileName}' en '{dataDirectory}'.");
            }

            var json = File.ReadAllText(fullPath);
            var parsed = ParseAndValidate(json, fileName);

            if (!seenTemplateCodes.Add(parsed.Template.Code))
            {
                throw new InvalidOperationException(
                    $"Código de plantilla duplicado '{parsed.Template.Code}' al cargar '{fileName}'.");
            }

            loaded.Add(parsed);
        }

        return loaded;
    }

    public static CatalogStructureDocumentData ParseAndValidate(string json, string sourceName = "catalog-v2.json")
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException($"El archivo '{sourceName}' está vacío.");
        }

        using (var rawDoc = JsonDocument.Parse(json))
        {
            EnsureNoForbiddenPriceProperties(rawDoc.RootElement, sourceName, "$");
        }

        var dto = JsonSerializer.Deserialize<RawCatalogStructureDocument>(json, SerializerOptions)
            ?? throw new InvalidOperationException($"No se pudo deserializar '{sourceName}'.");

        if (!string.Equals(dto.SchemaVersion?.Trim(), ExpectedSchemaVersion, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"'{sourceName}': schemaVersion '{dto.SchemaVersion ?? "null"}' no soportado. Se requiere '{ExpectedSchemaVersion}'.");
        }

        if (dto.IncludesPrices)
        {
            throw new InvalidOperationException(
                $"'{sourceName}': includesPrices debe ser false; los datasets estructurales no pueden incluir precios.");
        }

        if (dto.Template is null)
        {
            throw new InvalidOperationException($"'{sourceName}': la sección 'template' es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(dto.Template.Code)
            || !Enum.TryParse<PresetTypology>(dto.Template.Code.Trim(), ignoreCase: true, out var typology)
            || !Enum.IsDefined(typology))
        {
            throw new InvalidOperationException(
                $"'{sourceName}': código de tipología '{dto.Template.Code ?? "null"}' inválido.");
        }

        if (string.IsNullOrWhiteSpace(dto.Template.Name))
        {
            throw new InvalidOperationException($"'{sourceName}': el nombre de la plantilla es obligatorio.");
        }

        if (dto.Chapters is null || dto.Chapters.Count == 0)
        {
            throw new InvalidOperationException($"'{sourceName}': debe contener al menos un rubro.");
        }

        var schedulingDefaults = ParseSchedulingDefaults(dto.SchedulingDefaults, sourceName);

        var normalizedTemplateCode = dto.Template.Code.Trim().ToUpperInvariant();
        var chapterCodes = new HashSet<string>(StringComparer.Ordinal);
        var allItemCodes = new HashSet<string>(StringComparer.Ordinal);
        var chapters = new List<CatalogStructureChapterData>(dto.Chapters.Count);
        var rawItemPredecessorLinks = new List<(string ItemCode, RawItemPredecessor Pred)>();

        var chapterFallbackOrder = 0;
        foreach (var rawChapter in dto.Chapters)
        {
            chapterFallbackOrder++;
            var validChapterCode = AlphanumericCode.Create(rawChapter.Code, AlphanumericCodeLevel.Category).Value;
            if (!chapterCodes.Add(validChapterCode))
            {
                throw new InvalidOperationException(
                    $"'{sourceName}': código de rubro duplicado '{validChapterCode}'.");
            }

            if (string.IsNullOrWhiteSpace(rawChapter.Name))
            {
                throw new InvalidOperationException(
                    $"'{sourceName}': el rubro '{validChapterCode}' requiere nombre.");
            }

            if (rawChapter.SubChapters is null || rawChapter.SubChapters.Count == 0)
            {
                throw new InvalidOperationException(
                    $"'{sourceName}': el rubro '{validChapterCode}' debe contener al menos un subrubro.");
            }

            var subCodes = new HashSet<string>(StringComparer.Ordinal);
            var subChapters = new List<CatalogStructureSubChapterData>(rawChapter.SubChapters.Count);

            var subFallbackOrder = 0;
            foreach (var rawSub in rawChapter.SubChapters)
            {
                subFallbackOrder++;
                var validSubCode = AlphanumericCodeGenerator.ValidateSubChapterCode(rawSub.Code, validChapterCode);
                if (!subCodes.Add(validSubCode))
                {
                    throw new InvalidOperationException(
                        $"'{sourceName}': código de subrubro duplicado '{validSubCode}'.");
                }

                if (string.IsNullOrWhiteSpace(rawSub.Name))
                {
                    throw new InvalidOperationException(
                        $"'{sourceName}': el subrubro '{validSubCode}' requiere nombre.");
                }

                if (rawSub.Items is null || rawSub.Items.Count == 0)
                {
                    throw new InvalidOperationException(
                        $"'{sourceName}': el subrubro '{validSubCode}' debe contener al menos un ítem.");
                }

                var itemCodes = new HashSet<string>(StringComparer.Ordinal);
                var items = new List<CatalogStructureItemData>(rawSub.Items.Count);

                var itemOrder = 0;
                foreach (var rawItem in rawSub.Items)
                {
                    itemOrder++;
                    var validItemCode = AlphanumericCodeGenerator.ValidateItemCode(rawItem.Code, validSubCode);
                    if (!itemCodes.Add(validItemCode) || !allItemCodes.Add(validItemCode))
                    {
                        throw new InvalidOperationException(
                            $"'{sourceName}': código de ítem duplicado '{validItemCode}'.");
                    }

                    if (string.IsNullOrWhiteSpace(rawItem.Name))
                    {
                        throw new InvalidOperationException(
                            $"'{sourceName}': el ítem '{validItemCode}' requiere nombre.");
                    }

                    var normalizedUnit = UnitOfMeasure.Normalize(rawItem.UnitOfMeasure, nameof(rawItem.UnitOfMeasure));
                    var normalizedTrade = LaborTradeCatalog.NormalizeRequired(rawItem.LaborTrade, nameof(rawItem.LaborTrade));
                    var normalizedSourceRef = CatalogItem.NormalizeSourceReferenceCode(rawItem.SourceReferenceCode);

                    if (rawItem.StandardLaborHoursPerUnit <= 0m)
                    {
                        throw new InvalidOperationException(
                            $"'{sourceName}': el ítem '{validItemCode}' debe tener standardLaborHoursPerUnit > 0.");
                    }

                    if (rawItem.LaborConditioningFactor < MinStructureConditioningFactor)
                    {
                        throw new InvalidOperationException(
                            $"'{sourceName}': el ítem '{validItemCode}' debe tener laborConditioningFactor >= {MinStructureConditioningFactor:F6}.");
                    }

                    var officialHours = rawItem.OfficialHoursPerUnit ?? 0m;
                    var helperHours = rawItem.HelperHoursPerUnit ?? 0m;
                    if (officialHours <= 0m && helperHours <= 0m)
                    {
                        officialHours = rawItem.StandardLaborHoursPerUnit;
                    }

                    var defaultOfficials = rawItem.DefaultOfficials ?? (officialHours > 0m ? 1 : 0);
                    var defaultHelpers = rawItem.DefaultHelpers ?? (helperHours > 0m ? 1 : 0);
                    var recommendedMaxCrews = rawItem.RecommendedMaxCrews ?? CatalogItem.DefaultRecommendedMaxCrews;
                    var technicalLagDays = rawItem.TechnicalLagDays ?? 0;

                    var productivity = CatalogItem.ValidateCrewProductivity(
                        officialHours,
                        helperHours,
                        defaultOfficials,
                        defaultHelpers,
                        recommendedMaxCrews,
                        technicalLagDays,
                        rawItem.ProductivitySourceReference);

                    if (productivity.OfficialHoursPerUnit > 0m && productivity.DefaultOfficials < 1)
                    {
                        throw new InvalidOperationException(
                            $"'{sourceName}': el ítem '{validItemCode}' requiere defaultOfficials >= 1 cuando officialHoursPerUnit > 0.");
                    }

                    if (productivity.HelperHoursPerUnit > 0m && productivity.DefaultHelpers < 1)
                    {
                        throw new InvalidOperationException(
                            $"'{sourceName}': el ítem '{validItemCode}' requiere defaultHelpers >= 1 cuando helperHoursPerUnit > 0.");
                    }

                    if (rawItem.DefaultItemPredecessors is { Count: > 0 })
                    {
                        foreach (var pred in rawItem.DefaultItemPredecessors)
                        {
                            rawItemPredecessorLinks.Add((validItemCode, pred));
                        }
                    }

                    items.Add(new CatalogStructureItemData(
                        validItemCode,
                        normalizedSourceRef,
                        rawItem.Name.Trim(),
                        normalizedUnit,
                        normalizedTrade,
                        rawItem.CrewComposition?.Trim() ?? string.Empty,
                        MoneyRounding.RoundRate(rawItem.StandardLaborHoursPerUnit),
                        MoneyRounding.RoundRate(rawItem.LaborConditioningFactor),
                        rawItem.LaborConditioningNotes?.Trim() ?? string.Empty,
                        rawItem.RequiredEquipmentNotes?.Trim() ?? string.Empty,
                        productivity.OfficialHoursPerUnit,
                        productivity.HelperHoursPerUnit,
                        productivity.DefaultOfficials,
                        productivity.DefaultHelpers,
                        productivity.RecommendedMaxCrews,
                        productivity.TechnicalLagDays,
                        productivity.ProductivitySourceReference,
                        itemOrder));
                }

                subChapters.Add(new CatalogStructureSubChapterData(
                    validSubCode,
                    rawSub.Name.Trim(),
                    string.IsNullOrWhiteSpace(rawSub.Description) ? null : rawSub.Description.Trim(),
                    rawSub.SortOrder > 0 ? rawSub.SortOrder : subFallbackOrder,
                    items));
            }

            chapters.Add(new CatalogStructureChapterData(
                validChapterCode,
                rawChapter.Name.Trim(),
                string.IsNullOrWhiteSpace(rawChapter.Description) ? null : rawChapter.Description.Trim(),
                rawChapter.SortOrder > 0 ? rawChapter.SortOrder : chapterFallbackOrder,
                subChapters));
        }

        // Validate chapter dependencies
        var chapterDependencies = new List<CatalogChapterDependencyData>();
        var seenChapterDepKeys = new HashSet<(string ChapterCode, string PredecessorCode)>();
        if (dto.ChapterDependencies is { Count: > 0 })
        {
            foreach (var rawDep in dto.ChapterDependencies)
            {
                var chCode = AlphanumericCode.Create(rawDep.ChapterCode, AlphanumericCodeLevel.Category).Value;
                var predCode = AlphanumericCode.Create(rawDep.PredecessorChapterCode, AlphanumericCodeLevel.Category).Value;

                if (!chapterCodes.Contains(chCode))
                {
                    throw new InvalidOperationException(
                        $"'{sourceName}': chapterDependencies referencia rubro inexistente '{chCode}'.");
                }

                if (!chapterCodes.Contains(predCode))
                {
                    throw new InvalidOperationException(
                        $"'{sourceName}': chapterDependencies referencia rubro predecesor inexistente '{predCode}'.");
                }

                if (string.Equals(chCode, predCode, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"'{sourceName}': el rubro '{chCode}' no puede depender de sí mismo.");
                }

                if (!seenChapterDepKeys.Add((chCode, predCode)))
                {
                    throw new InvalidOperationException(
                        $"'{sourceName}': dependencia de rubro duplicada '{chCode}' <- '{predCode}'.");
                }

                var depType = ScheduleEnumConversions.ParseDependencyType(rawDep.DependencyType);
                chapterDependencies.Add(new CatalogChapterDependencyData(
                    chCode,
                    predCode,
                    depType,
                    rawDep.LagDays,
                    rawDep.Reason?.Trim() ?? string.Empty));
            }
        }

        // Validate item dependencies
        var itemDependencies = new List<CatalogItemDependencyData>();
        var seenItemDepKeys = new HashSet<(string ItemCode, string PredecessorCode)>();
        foreach (var (itemCode, rawPred) in rawItemPredecessorLinks)
        {
            if (string.IsNullOrWhiteSpace(rawPred.PredecessorItemCode))
            {
                throw new InvalidOperationException(
                    $"'{sourceName}': el ítem '{itemCode}' tiene una predecesora sin predecessorItemCode.");
            }

            var predCode = rawPred.PredecessorItemCode.Trim().ToUpperInvariant();
            if (!allItemCodes.Contains(predCode))
            {
                throw new InvalidOperationException(
                    $"'{sourceName}': el ítem '{itemCode}' referencia ítem predecesor inexistente '{predCode}'.");
            }

            if (string.Equals(itemCode, predCode, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"'{sourceName}': el ítem '{itemCode}' no puede depender de sí mismo.");
            }

            if (!seenItemDepKeys.Add((itemCode, predCode)))
            {
                throw new InvalidOperationException(
                    $"'{sourceName}': dependencia de ítem duplicada '{itemCode}' <- '{predCode}'.");
            }

            var depType = ScheduleEnumConversions.ParseDependencyType(rawPred.DependencyType);
            itemDependencies.Add(new CatalogItemDependencyData(
                itemCode,
                predCode,
                depType,
                rawPred.LagDays));
        }

        return new CatalogStructureDocumentData(
            ExpectedSchemaVersion,
            IncludesPrices: false,
            new CatalogStructureTemplateData(
                typology,
                normalizedTemplateCode,
                dto.Template.Name.Trim(),
                dto.Template.Description?.Trim() ?? string.Empty),
            schedulingDefaults,
            chapters,
            chapterDependencies,
            itemDependencies);
    }

    private static CatalogSchedulingDefaultsData ParseSchedulingDefaults(
        RawSchedulingDefaults? raw,
        string sourceName)
    {
        if (raw is null)
        {
            return new CatalogSchedulingDefaultsData(
                BudgetVersion.DefaultWorkdayHours,
                IncludeSaturdays: false,
                "CEILING_WHOLE_WORKING_DAY",
                AllowHalfDays: false,
                "BOTTLENECK_MAX_OFFICIAL_HELPER");
        }

        if (raw.WorkdayHours <= 0m || raw.WorkdayHours > 24m)
        {
            throw new InvalidOperationException(
                $"'{sourceName}': schedulingDefaults.workdayHours debe estar entre 0 y 24.");
        }

        return new CatalogSchedulingDefaultsData(
            MoneyRounding.RoundCurrency(raw.WorkdayHours),
            raw.IncludeSaturdays,
            string.IsNullOrWhiteSpace(raw.RoundingPolicy) ? "CEILING_WHOLE_WORKING_DAY" : raw.RoundingPolicy.Trim(),
            raw.AllowHalfDays,
            string.IsNullOrWhiteSpace(raw.LaborFormula) ? "BOTTLENECK_MAX_OFFICIAL_HELPER" : raw.LaborFormula.Trim());
    }

    private static string ResolveDataDirectory(string? baseDirectory)
    {
        if (!string.IsNullOrWhiteSpace(baseDirectory))
        {
            return baseDirectory;
        }

        var outputDir = Path.Combine(AppContext.BaseDirectory, "Persistence", "Seeding", "Data");
        if (Directory.Exists(outputDir))
        {
            return outputDir;
        }

        throw new DirectoryNotFoundException(
            $"No se encontró el directorio de datasets estructurales en '{outputDir}'.");
    }

    private static void EnsureNoForbiddenPriceProperties(JsonElement element, string sourceName, string path)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (ForbiddenPriceProperties.Contains(property.Name))
                    {
                        throw new InvalidOperationException(
                            $"'{sourceName}': propiedad de precio/APU no permitida '{property.Name}' en '{path}'.");
                    }

                    EnsureNoForbiddenPriceProperties(property.Value, sourceName, $"{path}.{property.Name}");
                }

                break;

            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    EnsureNoForbiddenPriceProperties(item, sourceName, $"{path}[{index}]");
                    index++;
                }

                break;
        }
    }

    private sealed class RawCatalogStructureDocument
    {
        [JsonPropertyName("schemaVersion")]
        public string? SchemaVersion { get; init; }

        [JsonPropertyName("includesPrices")]
        public bool IncludesPrices { get; init; }

        [JsonPropertyName("template")]
        public RawTemplate? Template { get; init; }

        [JsonPropertyName("schedulingDefaults")]
        public RawSchedulingDefaults? SchedulingDefaults { get; init; }

        [JsonPropertyName("chapters")]
        public List<RawChapter>? Chapters { get; init; }

        [JsonPropertyName("chapterDependencies")]
        public List<RawChapterDependency>? ChapterDependencies { get; init; }
    }

    private sealed class RawTemplate
    {
        [JsonPropertyName("code")]
        public string? Code { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("description")]
        public string? Description { get; init; }
    }

    private sealed class RawSchedulingDefaults
    {
        [JsonPropertyName("workdayHours")]
        public decimal WorkdayHours { get; init; } = BudgetVersion.DefaultWorkdayHours;

        [JsonPropertyName("includeSaturdays")]
        public bool IncludeSaturdays { get; init; }

        [JsonPropertyName("roundingPolicy")]
        public string? RoundingPolicy { get; init; }

        [JsonPropertyName("allowHalfDays")]
        public bool AllowHalfDays { get; init; }

        [JsonPropertyName("laborFormula")]
        public string? LaborFormula { get; init; }
    }

    private sealed class RawChapter
    {
        [JsonPropertyName("code")]
        public string Code { get; init; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; init; } = string.Empty;

        [JsonPropertyName("description")]
        public string? Description { get; init; }

        [JsonPropertyName("sortOrder")]
        public int SortOrder { get; init; }

        [JsonPropertyName("subChapters")]
        public List<RawSubChapter>? SubChapters { get; init; }
    }

    private sealed class RawSubChapter
    {
        [JsonPropertyName("code")]
        public string Code { get; init; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; init; } = string.Empty;

        [JsonPropertyName("description")]
        public string? Description { get; init; }

        [JsonPropertyName("sortOrder")]
        public int SortOrder { get; init; }

        [JsonPropertyName("items")]
        public List<RawItem>? Items { get; init; }
    }

    private sealed class RawItem
    {
        [JsonPropertyName("code")]
        public string Code { get; init; } = string.Empty;

        [JsonPropertyName("sourceReferenceCode")]
        public string? SourceReferenceCode { get; init; }

        [JsonPropertyName("name")]
        public string Name { get; init; } = string.Empty;

        [JsonPropertyName("unitOfMeasure")]
        public string UnitOfMeasure { get; init; } = string.Empty;

        [JsonPropertyName("laborTrade")]
        public string LaborTrade { get; init; } = string.Empty;

        [JsonPropertyName("crewComposition")]
        public string? CrewComposition { get; init; }

        [JsonPropertyName("standardLaborHoursPerUnit")]
        public decimal StandardLaborHoursPerUnit { get; init; }

        [JsonPropertyName("laborConditioningFactor")]
        public decimal LaborConditioningFactor { get; init; }

        [JsonPropertyName("laborConditioningNotes")]
        public string? LaborConditioningNotes { get; init; }

        [JsonPropertyName("requiredEquipmentNotes")]
        public string? RequiredEquipmentNotes { get; init; }

        [JsonPropertyName("officialHoursPerUnit")]
        public decimal? OfficialHoursPerUnit { get; init; }

        [JsonPropertyName("helperHoursPerUnit")]
        public decimal? HelperHoursPerUnit { get; init; }

        [JsonPropertyName("defaultOfficials")]
        public int? DefaultOfficials { get; init; }

        [JsonPropertyName("defaultHelpers")]
        public int? DefaultHelpers { get; init; }

        [JsonPropertyName("recommendedMaxCrews")]
        public int? RecommendedMaxCrews { get; init; }

        [JsonPropertyName("technicalLagDays")]
        public int? TechnicalLagDays { get; init; }

        [JsonPropertyName("productivitySourceReference")]
        public string? ProductivitySourceReference { get; init; }

        [JsonPropertyName("defaultItemPredecessors")]
        public List<RawItemPredecessor>? DefaultItemPredecessors { get; init; }
    }

    private sealed class RawChapterDependency
    {
        [JsonPropertyName("chapterCode")]
        public string ChapterCode { get; init; } = string.Empty;

        [JsonPropertyName("predecessorChapterCode")]
        public string PredecessorChapterCode { get; init; } = string.Empty;

        [JsonPropertyName("dependencyType")]
        public string? DependencyType { get; init; }

        [JsonPropertyName("lagDays")]
        public int LagDays { get; init; }

        [JsonPropertyName("reason")]
        public string? Reason { get; init; }
    }

    private sealed class RawItemPredecessor
    {
        [JsonPropertyName("predecessorItemCode")]
        public string PredecessorItemCode { get; init; } = string.Empty;

        [JsonPropertyName("dependencyType")]
        public string? DependencyType { get; init; }

        [JsonPropertyName("lagDays")]
        public int LagDays { get; init; }
    }
}

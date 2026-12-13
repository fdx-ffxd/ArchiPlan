namespace ArchBudget.Domain.Entities;

public enum ScheduleDependencyType
{
    FS = 1,
    SS = 2,
    FF = 3
}

public enum ScheduleTaskLevel
{
    ChapterSummary = 1,
    Item = 2
}

public static class ScheduleEnumConversions
{
    public static ScheduleDependencyType ParseDependencyType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return ScheduleDependencyType.FS;
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "FS" => ScheduleDependencyType.FS,
            "SS" => ScheduleDependencyType.SS,
            "FF" => ScheduleDependencyType.FF,
            _ => throw new ArgumentException(
                $"Tipo de dependencia no válido: '{raw}'. Valores permitidos: FS, SS, FF.",
                nameof(raw))
        };
    }

    public static string ToCode(this ScheduleDependencyType dependencyType) => dependencyType switch
    {
        ScheduleDependencyType.FS => "FS",
        ScheduleDependencyType.SS => "SS",
        ScheduleDependencyType.FF => "FF",
        _ => throw new ArgumentOutOfRangeException(nameof(dependencyType), dependencyType, "Tipo de dependencia no soportado.")
    };

    public static ScheduleTaskLevel ParseTaskLevel(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return ScheduleTaskLevel.Item;
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "CHAPTER_SUMMARY" or "CHAPTERSUMMARY" => ScheduleTaskLevel.ChapterSummary,
            "ITEM" => ScheduleTaskLevel.Item,
            _ => throw new ArgumentException(
                $"Nivel de tarea no válido: '{raw}'. Valores permitidos: CHAPTER_SUMMARY, ITEM.",
                nameof(raw))
        };
    }

    public static string ToCode(this ScheduleTaskLevel level) => level switch
    {
        ScheduleTaskLevel.ChapterSummary => "CHAPTER_SUMMARY",
        ScheduleTaskLevel.Item => "ITEM",
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Nivel de tarea no soportado.")
    };
}

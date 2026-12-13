namespace ArchBudget.Domain.Common;

public static class UnitOfMeasure
{
    public static IReadOnlyList<string> AllowedUnits { get; } =
        ["m2", "m3", "m", "kg", "u", "gl", "hs", "jnal"];

    private static readonly Dictionary<string, string> CanonicalLookup =
        AllowedUnits.ToDictionary(u => u, u => u, StringComparer.OrdinalIgnoreCase);

    public static bool IsValid(string? unit) =>
        !string.IsNullOrWhiteSpace(unit) && CanonicalLookup.ContainsKey(unit.Trim());

    public static string Normalize(string? unit, string paramName = "unit")
    {
        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new ArgumentException(
                $"La unidad de medida es obligatoria. Unidades permitidas: {string.Join(", ", AllowedUnits)}.",
                paramName);
        }

        var trimmed = unit.Trim();
        if (!CanonicalLookup.TryGetValue(trimmed, out var canonical))
        {
            throw new ArgumentException(
                $"Unidad de medida '{unit}' no permitida. Unidades admitidas: {string.Join(", ", AllowedUnits)}.",
                paramName);
        }

        return canonical;
    }
}

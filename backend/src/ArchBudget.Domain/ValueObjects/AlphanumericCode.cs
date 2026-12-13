using System.Text.RegularExpressions;

namespace ArchBudget.Domain.ValueObjects;

public enum AlphanumericCodeLevel
{
    Project = 1,
    Category = 2,
    Subcategory = 3,
    Item = 4,
    Resource = 5
}

public sealed partial record AlphanumericCode
{
    public string Value { get; }
    public AlphanumericCodeLevel Level { get; }

    private AlphanumericCode(string value, AlphanumericCodeLevel level)
    {
        Value = value;
        Level = level;
    }

    public static AlphanumericCode Create(string value, AlphanumericCodeLevel expectedLevel)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("El código alfanumérico es obligatorio.", nameof(value));
        }

        var normalized = value.Trim().ToUpperInvariant();
        var isValid = expectedLevel switch
        {
            AlphanumericCodeLevel.Project => ProjectCodeRegex().IsMatch(normalized),
            AlphanumericCodeLevel.Category => CategoryCodeRegex().IsMatch(normalized),
            AlphanumericCodeLevel.Subcategory => SubcategoryCodeRegex().IsMatch(normalized),
            AlphanumericCodeLevel.Item => ItemCodeRegex().IsMatch(normalized),
            AlphanumericCodeLevel.Resource => ResourceCodeRegex().IsMatch(normalized),
            _ => throw new ArgumentOutOfRangeException(
                nameof(expectedLevel),
                expectedLevel,
                "El nivel de codificación especificado no es válido.")
        };

        if (!isValid)
        {
            throw new ArgumentException(
                $"El código '{value}' no cumple el formato obligatorio para el nivel {expectedLevel}.",
                nameof(value));
        }

        return new AlphanumericCode(normalized, expectedLevel);
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^PRY-\d{4}-(00[1-9]|0[1-9]\d|[1-9]\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex ProjectCodeRegex();

    [GeneratedRegex(@"^R(0[1-9]|[1-9]\d)$", RegexOptions.CultureInvariant)]
    private static partial Regex CategoryCodeRegex();

    [GeneratedRegex(@"^R(0[1-9]|[1-9]\d)\.(0[1-9]|[1-9]\d)$", RegexOptions.CultureInvariant)]
    private static partial Regex SubcategoryCodeRegex();

    [GeneratedRegex(@"^R(0[1-9]|[1-9]\d)\.(0[1-9]|[1-9]\d)\.(00[1-9]|0[1-9]\d|[1-9]\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex ItemCodeRegex();

    [GeneratedRegex(@"^(MAT|MO|EQ|SC)-(000[1-9]|00[1-9]\d|0[1-9]\d{2}|[1-9]\d{3})$", RegexOptions.CultureInvariant)]
    private static partial Regex ResourceCodeRegex();
}

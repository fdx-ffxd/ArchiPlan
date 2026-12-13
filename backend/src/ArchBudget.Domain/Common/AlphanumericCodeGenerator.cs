using System.Globalization;
using ArchBudget.Domain.Entities;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Common;

public static class AlphanumericCodeGenerator
{
    public static string GetResourcePrefix(ResourceType resourceType) => resourceType switch
    {
        ResourceType.Material => "MAT",
        ResourceType.Labor => "MO",
        ResourceType.Equipment => "EQ",
        ResourceType.Subcontract => "SC",
        _ => throw new ArgumentOutOfRangeException(
            nameof(resourceType),
            resourceType,
            "Tipo de insumo no válido.")
    };

    public static string NextProjectCode(int year, IEnumerable<string> existingCodes)
    {
        ArgumentNullException.ThrowIfNull(existingCodes);
        if (year < 2000 || year > 2999)
        {
            throw new ArgumentOutOfRangeException(nameof(year), year, "El año del proyecto debe estar entre 2000 y 2999.");
        }

        var prefix = string.Create(CultureInfo.InvariantCulture, $"PRY-{year:D4}-");
        var maxNumber = 0;

        foreach (var raw in existingCodes)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var normalized = raw.Trim().ToUpperInvariant();
            if (!normalized.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var suffix = normalized[prefix.Length..];
            if (int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var num) && num > maxNumber)
            {
                maxNumber = num;
            }
        }

        var next = maxNumber + 1;
        if (next > 999)
        {
            throw new InvalidOperationException($"Se alcanzó el límite máximo de 999 proyectos para el año {year}.");
        }

        var generated = string.Create(CultureInfo.InvariantCulture, $"{prefix}{next:D3}");
        return AlphanumericCode.Create(generated, AlphanumericCodeLevel.Project).Value;
    }

    public static string NextChapterCode(IEnumerable<string> existingCodes)
    {
        ArgumentNullException.ThrowIfNull(existingCodes);
        var maxNumber = 0;

        foreach (var raw in existingCodes)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var normalized = raw.Trim().ToUpperInvariant();
            if (normalized.Length == 3
                && normalized[0] == 'R'
                && int.TryParse(normalized[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var num)
                && num > maxNumber)
            {
                maxNumber = num;
            }
        }

        var next = maxNumber + 1;
        if (next > 99)
        {
            throw new InvalidOperationException("Se alcanzó el límite máximo de 99 rubros (R99).");
        }

        var generated = string.Create(CultureInfo.InvariantCulture, $"R{next:D2}");
        return AlphanumericCode.Create(generated, AlphanumericCodeLevel.Category).Value;
    }

    public static string NextSubChapterCode(string chapterCode, IEnumerable<string> existingCodes)
    {
        ArgumentNullException.ThrowIfNull(existingCodes);
        var validChapter = AlphanumericCode.Create(chapterCode, AlphanumericCodeLevel.Category).Value;
        var prefix = $"{validChapter}.";
        var maxNumber = 0;

        foreach (var raw in existingCodes)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var normalized = raw.Trim().ToUpperInvariant();
            if (!normalized.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var suffix = normalized[prefix.Length..];
            if (int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var num) && num > maxNumber)
            {
                maxNumber = num;
            }
        }

        var next = maxNumber + 1;
        if (next > 99)
        {
            throw new InvalidOperationException($"Se alcanzó el límite máximo de 99 subrubros para {validChapter}.");
        }

        var generated = string.Create(CultureInfo.InvariantCulture, $"{prefix}{next:D2}");
        return AlphanumericCode.Create(generated, AlphanumericCodeLevel.Subcategory).Value;
    }

    public static string NextItemCode(string subChapterCode, IEnumerable<string> existingCodes)
    {
        ArgumentNullException.ThrowIfNull(existingCodes);
        var validSubChapter = AlphanumericCode.Create(subChapterCode, AlphanumericCodeLevel.Subcategory).Value;
        var prefix = $"{validSubChapter}.";
        var maxNumber = 0;

        foreach (var raw in existingCodes)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var normalized = raw.Trim().ToUpperInvariant();
            if (!normalized.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var suffix = normalized[prefix.Length..];
            if (int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var num) && num > maxNumber)
            {
                maxNumber = num;
            }
        }

        var next = maxNumber + 1;
        if (next > 999)
        {
            throw new InvalidOperationException($"Se alcanzó el límite máximo de 999 ítems para {validSubChapter}.");
        }

        var generated = string.Create(CultureInfo.InvariantCulture, $"{prefix}{next:D3}");
        return AlphanumericCode.Create(generated, AlphanumericCodeLevel.Item).Value;
    }

    public static string NextResourceCode(ResourceType resourceType, IEnumerable<string> existingCodes)
    {
        ArgumentNullException.ThrowIfNull(existingCodes);
        var prefix = $"{GetResourcePrefix(resourceType)}-";
        var maxNumber = 0;

        foreach (var raw in existingCodes)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var normalized = raw.Trim().ToUpperInvariant();
            if (!normalized.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var suffix = normalized[prefix.Length..];
            if (int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var num) && num > maxNumber)
            {
                maxNumber = num;
            }
        }

        var next = maxNumber + 1;
        if (next > 9999)
        {
            throw new InvalidOperationException($"Se alcanzó el límite máximo de 9999 insumos para el prefijo {prefix}.");
        }

        var generated = string.Create(CultureInfo.InvariantCulture, $"{prefix}{next:D4}");
        return AlphanumericCode.Create(generated, AlphanumericCodeLevel.Resource).Value;
    }

    public static string ValidateSubChapterCode(string subChapterCode, string parentChapterCode)
    {
        var validParent = AlphanumericCode.Create(parentChapterCode, AlphanumericCodeLevel.Category).Value;
        var validSub = AlphanumericCode.Create(subChapterCode, AlphanumericCodeLevel.Subcategory).Value;

        if (!validSub.StartsWith($"{validParent}.", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"El subrubro '{validSub}' no pertenece al rubro padre '{validParent}'.",
                nameof(subChapterCode));
        }

        return validSub;
    }

    public static string ValidateItemCode(string itemCode, string parentSubChapterCode)
    {
        var validParent = AlphanumericCode.Create(parentSubChapterCode, AlphanumericCodeLevel.Subcategory).Value;
        var validItem = AlphanumericCode.Create(itemCode, AlphanumericCodeLevel.Item).Value;

        if (!validItem.StartsWith($"{validParent}.", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"El ítem '{validItem}' no pertenece al subrubro padre '{validParent}'.",
                nameof(itemCode));
        }

        return validItem;
    }

    public static string ValidateResourceCode(string resourceCode, ResourceType resourceType)
    {
        var validCode = AlphanumericCode.Create(resourceCode, AlphanumericCodeLevel.Resource).Value;
        var expectedPrefix = $"{GetResourcePrefix(resourceType)}-";

        if (!validCode.StartsWith(expectedPrefix, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"El código de insumo '{validCode}' debe iniciar con '{expectedPrefix}' para el tipo {resourceType}.",
                nameof(resourceCode));
        }

        return validCode;
    }
}

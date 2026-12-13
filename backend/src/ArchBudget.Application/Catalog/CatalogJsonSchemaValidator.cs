using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Application.Catalog;

public static class CatalogJsonSchemaValidator
{
    public const string SupportedSchemaVersion = "1.0";

    public static IReadOnlyList<string> Validate(CatalogExportDocument? document)
    {
        var errors = new List<string>();
        if (document is null)
        {
            errors.Add("El documento JSON de catálogo es obligatorio.");
            return errors;
        }

        if (!string.Equals(document.SchemaVersion?.Trim(), SupportedSchemaVersion, StringComparison.Ordinal))
        {
            errors.Add(
                $"Versión de esquema no soportada ('{document.SchemaVersion ?? "null"}'). Se requiere schemaVersion '{SupportedSchemaVersion}'.");
        }

        var resources = document.Resources ?? [];
        var templates = document.Templates ?? [];

        if (resources.Count == 0 && templates.Count == 0)
        {
            errors.Add("El documento debe incluir al menos un insumo o una plantilla de catálogo.");
        }

        var resourceCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var resource in resources)
        {
            ValidateResourceEntry(resource, resourceCodes, errors);
        }

        var templateCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var template in templates)
        {
            ValidateTemplateEntry(template, templateCodes, errors);
        }

        return errors;
    }

    private static void ValidateResourceEntry(
        CatalogExportResourceEntry resource,
        HashSet<string> resourceCodes,
        List<string> errors)
    {
        if (!Enum.TryParse<ResourceType>(resource.Type?.Trim(), ignoreCase: true, out var parsedType)
            || !Enum.IsDefined(parsedType))
        {
            errors.Add($"Insumo '{resource.Code}': tipo '{resource.Type}' inválido (Material, Labor, Equipment, Subcontract).");
            return;
        }

        string normalizedCode;
        try
        {
            normalizedCode = AlphanumericCodeGenerator.ValidateResourceCode(resource.Code, parsedType);
        }
        catch (ArgumentException ex)
        {
            errors.Add(ex.Message);
            return;
        }

        if (!resourceCodes.Add(normalizedCode))
        {
            errors.Add($"Código de insumo duplicado en el lote JSON: '{normalizedCode}'.");
        }

        if (string.IsNullOrWhiteSpace(resource.Name))
        {
            errors.Add($"Insumo '{normalizedCode}': el nombre es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(resource.Unit))
        {
            errors.Add($"Insumo '{normalizedCode}': la unidad de medida es obligatoria.");
        }

        if (resource.UnitPrice < 0m)
        {
            errors.Add($"Insumo '{normalizedCode}': el precio unitario no puede ser negativo.");
        }

        try
        {
            _ = Money.Create(resource.UnitPrice, resource.CurrencyCode);
        }
        catch (ArgumentException ex)
        {
            errors.Add($"Insumo '{normalizedCode}': {ex.Message}");
        }

        if (resource.EffectiveDate == default)
        {
            errors.Add($"Insumo '{normalizedCode}': la fecha de vigencia es obligatoria.");
        }
    }

    private static void ValidateTemplateEntry(
        CatalogExportTemplateEntry template,
        HashSet<string> templateCodes,
        List<string> errors)
    {
        if (!Enum.TryParse<PresetTypology>(template.Typology?.Trim(), ignoreCase: true, out var typology)
            || !Enum.IsDefined(typology))
        {
            errors.Add($"Plantilla '{template.Code}': tipología '{template.Typology}' no válida.");
            return;
        }

        if (string.IsNullOrWhiteSpace(template.Code))
        {
            errors.Add("El código de plantilla es obligatorio.");
            return;
        }

        var normalizedTemplateCode = template.Code.Trim().ToUpperInvariant();
        if (!templateCodes.Add(normalizedTemplateCode))
        {
            errors.Add($"Código de plantilla duplicado en el lote JSON: '{normalizedTemplateCode}'.");
        }

        if (string.IsNullOrWhiteSpace(template.Name))
        {
            errors.Add($"Plantilla '{normalizedTemplateCode}': el nombre es obligatorio.");
        }

        var chapterCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var chapter in template.Chapters ?? [])
        {
            string validChapterCode;
            try
            {
                validChapterCode = AlphanumericCode.Create(chapter.Code, AlphanumericCodeLevel.Category).Value;
            }
            catch (ArgumentException ex)
            {
                errors.Add($"Plantilla '{normalizedTemplateCode}': {ex.Message}");
                continue;
            }

            if (!chapterCodes.Add(validChapterCode))
            {
                errors.Add($"Plantilla '{normalizedTemplateCode}': código de rubro duplicado '{validChapterCode}'.");
            }

            if (string.IsNullOrWhiteSpace(chapter.Name))
            {
                errors.Add($"Rubro '{validChapterCode}': el nombre es obligatorio.");
            }

            var subCodes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var sub in chapter.SubChapters ?? [])
            {
                string validSubCode;
                try
                {
                    validSubCode = AlphanumericCodeGenerator.ValidateSubChapterCode(sub.Code, validChapterCode);
                }
                catch (ArgumentException ex)
                {
                    errors.Add(ex.Message);
                    continue;
                }

                if (!subCodes.Add(validSubCode))
                {
                    errors.Add($"Rubro '{validChapterCode}': subrubro duplicado '{validSubCode}'.");
                }

                var itemCodes = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in sub.Items ?? [])
                {
                    string validItemCode;
                    try
                    {
                        validItemCode = AlphanumericCodeGenerator.ValidateItemCode(item.Code, validSubCode);
                    }
                    catch (ArgumentException ex)
                    {
                        errors.Add(ex.Message);
                        continue;
                    }

                    if (!itemCodes.Add(validItemCode))
                    {
                        errors.Add($"Subrubro '{validSubCode}': ítem duplicado '{validItemCode}'.");
                    }

                    if (string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Unit))
                    {
                        errors.Add($"Ítem '{validItemCode}': nombre y unidad son obligatorios.");
                    }
                    else if (!UnitOfMeasure.IsValid(item.Unit))
                    {
                        errors.Add(
                            $"Ítem '{validItemCode}': unidad '{item.Unit}' no permitida ({string.Join(", ", UnitOfMeasure.AllowedUnits)}).");
                    }

                    if (!string.IsNullOrWhiteSpace(item.SourceReferenceCode)
                        && item.SourceReferenceCode.Trim().Length > CatalogItem.MaxSourceReferenceCodeLength)
                    {
                        errors.Add(
                            $"Ítem '{validItemCode}': sourceReferenceCode supera los {CatalogItem.MaxSourceReferenceCodeLength} caracteres.");
                    }

                    if (item.LaborTrade is not null && !LaborTradeCatalog.TryParse(item.LaborTrade, out _))
                    {
                        errors.Add($"Ítem '{validItemCode}': laborTrade '{item.LaborTrade}' inválido.");
                    }

                    if (item.StandardLaborHoursPerUnit is < 0m)
                    {
                        errors.Add($"Ítem '{validItemCode}': standardLaborHoursPerUnit no puede ser negativo.");
                    }

                    if (item.LaborConditioningFactor is < CatalogItem.MinLaborConditioningFactor)
                    {
                        errors.Add(
                            $"Ítem '{validItemCode}': laborConditioningFactor debe ser mayor o igual a {CatalogItem.MinLaborConditioningFactor:F6}.");
                    }

                    foreach (var line in item.Resources ?? [])
                    {
                        try
                        {
                            _ = AlphanumericCode.Create(line.ResourceCode, AlphanumericCodeLevel.Resource);
                        }
                        catch (ArgumentException ex)
                        {
                            errors.Add($"Ítem '{validItemCode}': {ex.Message}");
                        }

                        if (line.Yield <= 0m)
                        {
                            errors.Add($"Ítem '{validItemCode}', insumo '{line.ResourceCode}': el rendimiento debe ser mayor a cero.");
                        }

                        if (line.WastePercentage < 0m || line.WastePercentage > 100m)
                        {
                            errors.Add($"Ítem '{validItemCode}', insumo '{line.ResourceCode}': el desperdicio debe estar entre 0 y 100.");
                        }
                    }
                }
            }
        }
    }
}

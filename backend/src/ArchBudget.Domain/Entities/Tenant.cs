using System.Text.RegularExpressions;

namespace ArchBudget.Domain.Entities;

public sealed partial class Tenant
{
    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? TaxId { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    private Tenant()
    {
    }

    public static Tenant Create(string code, string name, string? taxId, DateTimeOffset createdAtUtc)
    {
        var normalizedCode = NormalizeCode(code);
        var normalizedName = NormalizeName(name);
        var normalizedTaxId = NormalizeOptional(taxId, 50);

        return new Tenant
        {
            Id = Guid.NewGuid(),
            Code = normalizedCode,
            Name = normalizedName,
            TaxId = normalizedTaxId,
            IsActive = true,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void UpdateDetails(string name, string? taxId, bool isActive, DateTimeOffset updatedAtUtc)
    {
        Name = NormalizeName(name);
        TaxId = NormalizeOptional(taxId, 50);
        IsActive = isActive;
        UpdatedAtUtc = updatedAtUtc;
    }

    public void SetActive(bool isActive, DateTimeOffset updatedAtUtc)
    {
        IsActive = isActive;
        UpdatedAtUtc = updatedAtUtc;
    }

    private static string NormalizeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("El código del estudio es obligatorio.", nameof(code));
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (!TenantCodeRegex().IsMatch(normalized))
        {
            throw new ArgumentException(
                "El código del estudio debe tener entre 3 y 32 caracteres alfanuméricos o guiones.",
                nameof(code));
        }

        return normalized;
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del estudio es obligatorio.", nameof(name));
        }

        var trimmed = name.Trim();
        if (trimmed.Length > 200)
        {
            throw new ArgumentException("El nombre del estudio no puede superar los 200 caracteres.", nameof(name));
        }

        return trimmed;
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"El valor no puede superar los {maxLength} caracteres.", nameof(value));
        }

        return trimmed;
    }

    [GeneratedRegex("^[A-Z0-9-]{3,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex TenantCodeRegex();
}

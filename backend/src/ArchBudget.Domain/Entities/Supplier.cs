using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class Supplier : ITenantScopedEntity
{
    private readonly List<SupplierQuote> _quotes = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public string LegalName { get; private set; } = string.Empty;
    public string? TaxId { get; private set; }
    public string Specialty { get; private set; } = string.Empty;
    public string? ContactName { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public IReadOnlyCollection<SupplierQuote> Quotes => _quotes;

    private Supplier()
    {
    }

    public static Supplier Create(
        Guid tenantId,
        string legalName,
        string? taxId,
        string specialty,
        string? contactName,
        string? email,
        string? phone,
        string? notes,
        DateTimeOffset createdAtUtc)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        var validName = ValidateRequired(legalName, "La razón social del proveedor es obligatoria.", 200, nameof(legalName));
        var validSpecialty = ValidateRequired(specialty, "El rubro o especialidad del proveedor es obligatorio.", 200, nameof(specialty));

        return new Supplier
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            LegalName = validName,
            TaxId = TrimOptional(taxId, 32),
            Specialty = validSpecialty,
            ContactName = TrimOptional(contactName, 120),
            Email = TrimOptional(email, 180),
            Phone = TrimOptional(phone, 64),
            Notes = TrimOptional(notes, 1000),
            CreatedAtUtc = createdAtUtc
        };
    }

    public void Update(
        string legalName,
        string? taxId,
        string specialty,
        string? contactName,
        string? email,
        string? phone,
        string? notes,
        DateTimeOffset updatedAtUtc)
    {
        LegalName = ValidateRequired(legalName, "La razón social del proveedor es obligatoria.", 200, nameof(legalName));
        TaxId = TrimOptional(taxId, 32);
        Specialty = ValidateRequired(specialty, "El rubro o especialidad del proveedor es obligatorio.", 200, nameof(specialty));
        ContactName = TrimOptional(contactName, 120);
        Email = TrimOptional(email, 180);
        Phone = TrimOptional(phone, 64);
        Notes = TrimOptional(notes, 1000);
        UpdatedAtUtc = updatedAtUtc;
    }

    private static string ValidateRequired(string value, string error, int maxLength, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(error, paramName);
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"El campo supera el máximo de {maxLength} caracteres.", paramName);
        }

        return trimmed;
    }

    private static string? TrimOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }
}

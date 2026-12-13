using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public sealed class Project : ITenantScopedEntity
{
    private readonly List<BudgetVersion> _versions = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Location { get; private set; } = string.Empty;
    public decimal CoveredAreaM2 { get; private set; }
    public decimal SemiCoveredAreaM2 { get; private set; }
    public string ClientName { get; private set; } = string.Empty;
    public string? ClientTaxId { get; private set; }
    public string? ClientAddress { get; private set; }
    public string? ClientContact { get; private set; }
    public int ExecutionTermDays { get; private set; }
    public int OfferValidityDays { get; private set; }
    public string PaymentTerms { get; private set; } = string.Empty;
    public string Exclusions { get; private set; } = string.Empty;
    public string TechnicalNotes { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public IReadOnlyCollection<BudgetVersion> Versions => _versions;

    private Project()
    {
    }

    public static Project Create(
        Guid tenantId,
        string code,
        string name,
        string location,
        decimal coveredAreaM2,
        decimal semiCoveredAreaM2,
        string clientName,
        string? clientTaxId,
        string? clientAddress,
        string? clientContact,
        int executionTermDays,
        int offerValidityDays,
        string? paymentTerms,
        string? exclusions,
        string? technicalNotes,
        DateTimeOffset createdAtUtc)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        var validCode = AlphanumericCode.Create(code, AlphanumericCodeLevel.Project).Value;
        ValidateCommon(name, location, coveredAreaM2, semiCoveredAreaM2, clientName, executionTermDays, offerValidityDays);

        return new Project
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = validCode,
            Name = name.Trim(),
            Location = location.Trim(),
            CoveredAreaM2 = MoneyRounding.RoundQuantity(coveredAreaM2),
            SemiCoveredAreaM2 = MoneyRounding.RoundQuantity(semiCoveredAreaM2),
            ClientName = clientName.Trim(),
            ClientTaxId = NormalizeOptional(clientTaxId),
            ClientAddress = NormalizeOptional(clientAddress),
            ClientContact = NormalizeOptional(clientContact),
            ExecutionTermDays = executionTermDays,
            OfferValidityDays = offerValidityDays,
            PaymentTerms = paymentTerms?.Trim() ?? string.Empty,
            Exclusions = exclusions?.Trim() ?? string.Empty,
            TechnicalNotes = technicalNotes?.Trim() ?? string.Empty,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void UpdateCommercialData(
        string name,
        string location,
        decimal coveredAreaM2,
        decimal semiCoveredAreaM2,
        string clientName,
        string? clientTaxId,
        string? clientAddress,
        string? clientContact,
        int executionTermDays,
        int offerValidityDays,
        string? paymentTerms,
        string? exclusions,
        string? technicalNotes,
        DateTimeOffset updatedAtUtc)
    {
        ValidateCommon(name, location, coveredAreaM2, semiCoveredAreaM2, clientName, executionTermDays, offerValidityDays);

        Name = name.Trim();
        Location = location.Trim();
        CoveredAreaM2 = MoneyRounding.RoundQuantity(coveredAreaM2);
        SemiCoveredAreaM2 = MoneyRounding.RoundQuantity(semiCoveredAreaM2);
        ClientName = clientName.Trim();
        ClientTaxId = NormalizeOptional(clientTaxId);
        ClientAddress = NormalizeOptional(clientAddress);
        ClientContact = NormalizeOptional(clientContact);
        ExecutionTermDays = executionTermDays;
        OfferValidityDays = offerValidityDays;
        PaymentTerms = paymentTerms?.Trim() ?? string.Empty;
        Exclusions = exclusions?.Trim() ?? string.Empty;
        TechnicalNotes = technicalNotes?.Trim() ?? string.Empty;
        UpdatedAtUtc = updatedAtUtc;
    }

    private static void ValidateCommon(
        string name,
        string location,
        decimal coveredAreaM2,
        decimal semiCoveredAreaM2,
        string clientName,
        int executionTermDays,
        int offerValidityDays)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del proyecto es obligatorio.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(location))
        {
            throw new ArgumentException("La ubicación de la obra es obligatoria.", nameof(location));
        }

        if (coveredAreaM2 < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(coveredAreaM2), coveredAreaM2, "La superficie cubierta no puede ser negativa.");
        }

        if (semiCoveredAreaM2 < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(semiCoveredAreaM2), semiCoveredAreaM2, "La superficie semicubierta no puede ser negativa.");
        }

        if (string.IsNullOrWhiteSpace(clientName))
        {
            throw new ArgumentException("El nombre del comitente es obligatorio.", nameof(clientName));
        }

        if (executionTermDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(executionTermDays), executionTermDays, "El plazo de obra debe ser mayor a cero días.");
        }

        if (offerValidityDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offerValidityDays), offerValidityDays, "La validez de la oferta debe ser mayor a cero días.");
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

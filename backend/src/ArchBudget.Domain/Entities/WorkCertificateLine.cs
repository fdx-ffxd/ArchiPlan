using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class WorkCertificateLine : ITenantScopedEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid WorkCertificateId { get; private set; }
    public WorkCertificate? WorkCertificate { get; private set; }
    public Guid ProjectItemId { get; private set; }
    public string ItemCode { get; private set; } = string.Empty;
    public string ItemName { get; private set; } = string.Empty;
    public string Unit { get; private set; } = string.Empty;
    public string SourceVersionCode { get; private set; } = string.Empty;
    public decimal ContractQuantity { get; private set; }
    public decimal UnitPriceSnapshot { get; private set; }
    public decimal PreviousCertifiedQuantity { get; private set; }
    public decimal CurrentPeriodQuantity { get; private set; }
    public decimal AccumulatedQuantity { get; private set; }
    public decimal PreviousPercentage { get; private set; }
    public decimal CurrentPercentage { get; private set; }
    public decimal AccumulatedPercentage { get; private set; }
    public decimal CurrentPeriodAmount { get; private set; }
    public decimal AccumulatedAmount { get; private set; }

    private WorkCertificateLine()
    {
    }

    public static WorkCertificateLine Create(
        Guid tenantId,
        Guid workCertificateId,
        Guid projectItemId,
        string itemCode,
        string itemName,
        string unit,
        string sourceVersionCode,
        decimal contractQuantity,
        decimal unitPriceSnapshot,
        decimal previousCertifiedQuantity,
        decimal currentPeriodQuantity)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (workCertificateId == Guid.Empty)
        {
            throw new ArgumentException("El certificado padre es obligatorio.", nameof(workCertificateId));
        }

        if (projectItemId == Guid.Empty)
        {
            throw new ArgumentException("El ítem a certificar es obligatorio.", nameof(projectItemId));
        }

        if (contractQuantity <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(contractQuantity), contractQuantity, "La cantidad contratada del ítem debe ser mayor a cero.");
        }

        if (unitPriceSnapshot < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPriceSnapshot), unitPriceSnapshot, "El precio unitario no puede ser negativo.");
        }

        if (previousCertifiedQuantity < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(previousCertifiedQuantity), previousCertifiedQuantity, "La cantidad certificada anterior no puede ser negativa.");
        }

        if (currentPeriodQuantity < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(currentPeriodQuantity), currentPeriodQuantity, "La cantidad ejecutada en el período no puede ser negativa.");
        }

        var roundedContract = MoneyRounding.RoundQuantity(contractQuantity);
        var roundedUnitPrice = MoneyRounding.RoundMoney(unitPriceSnapshot);
        var roundedPrevious = MoneyRounding.RoundQuantity(previousCertifiedQuantity);
        var roundedCurrent = MoneyRounding.RoundQuantity(currentPeriodQuantity);
        var accumulated = MoneyRounding.RoundQuantity(roundedPrevious + roundedCurrent);

        if (accumulated > roundedContract)
        {
            throw new InvalidOperationException(
                $"El ítem {itemCode} supera el 100 % contratado (contratado: {roundedContract:F4}, acumulado anterior: {roundedPrevious:F4}, actual: {roundedCurrent:F4}). Para certificar excedentes apruebe un Adicional de Obra.");
        }

        var prevPct = MoneyRounding.Divide(roundedPrevious * 100m, roundedContract, MoneyRounding.AmountDecimals);
        var currPct = MoneyRounding.Divide(roundedCurrent * 100m, roundedContract, MoneyRounding.AmountDecimals);
        var accPct = MoneyRounding.Divide(accumulated * 100m, roundedContract, MoneyRounding.AmountDecimals);
        var currAmount = MoneyRounding.RoundMoney(roundedCurrent * roundedUnitPrice);
        var accAmount = MoneyRounding.RoundMoney(accumulated * roundedUnitPrice);

        return new WorkCertificateLine
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            WorkCertificateId = workCertificateId,
            ProjectItemId = projectItemId,
            ItemCode = itemCode.Trim().ToUpperInvariant(),
            ItemName = itemName.Trim(),
            Unit = unit.Trim(),
            SourceVersionCode = sourceVersionCode.Trim(),
            ContractQuantity = roundedContract,
            UnitPriceSnapshot = roundedUnitPrice,
            PreviousCertifiedQuantity = roundedPrevious,
            CurrentPeriodQuantity = roundedCurrent,
            AccumulatedQuantity = accumulated,
            PreviousPercentage = prevPct,
            CurrentPercentage = currPct,
            AccumulatedPercentage = accPct,
            CurrentPeriodAmount = currAmount,
            AccumulatedAmount = accAmount
        };
    }
}

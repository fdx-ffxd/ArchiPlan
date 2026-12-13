using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public enum ExecutionExpenseCategory
{
    Material = 1,
    ManoDeObra = 2,
    Equipo = 3,
    Subcontrato = 4,
    ItemGlobal = 5
}

public sealed class ActualExecutionExpense : ITenantScopedEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid BudgetVersionId { get; private set; }
    public Guid ProjectItemId { get; private set; }
    public Guid? ProjectItemResourceId { get; private set; }
    public DateOnly PaymentDate { get; private set; }
    public Guid? SupplierId { get; private set; }
    public string? SupplierName { get; private set; }
    public string? InvoiceNumber { get; private set; }
    public decimal ActualQuantity { get; private set; }
    public decimal PaidAmount { get; private set; }
    public string CurrencyCode { get; private set; } = string.Empty;
    public decimal AppliedExchangeRate { get; private set; }
    public ExecutionExpenseCategory Category { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    private ActualExecutionExpense()
    {
    }

    public static ActualExecutionExpense Create(
        Guid tenantId,
        Guid projectId,
        Guid budgetVersionId,
        Guid projectItemId,
        Guid? projectItemResourceId,
        DateOnly paymentDate,
        Guid? supplierId,
        string? supplierName,
        string? invoiceNumber,
        decimal actualQuantity,
        decimal paidAmount,
        string currencyCode,
        decimal appliedExchangeRate,
        ExecutionExpenseCategory category,
        string? notes,
        DateTimeOffset createdAtUtc)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("El proyecto es obligatorio.", nameof(projectId));
        }

        if (budgetVersionId == Guid.Empty)
        {
            throw new ArgumentException("La versión de presupuesto es obligatoria.", nameof(budgetVersionId));
        }

        if (projectItemId == Guid.Empty)
        {
            throw new ArgumentException("El ítem de presupuesto es obligatorio.", nameof(projectItemId));
        }

        ValidateFields(paymentDate, actualQuantity, paidAmount, appliedExchangeRate, category);
        var money = Money.Create(paidAmount, currencyCode);

        return new ActualExecutionExpense
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = projectId,
            BudgetVersionId = budgetVersionId,
            ProjectItemId = projectItemId,
            ProjectItemResourceId = projectItemResourceId,
            PaymentDate = paymentDate,
            SupplierId = supplierId,
            SupplierName = TrimOptional(supplierName, 200),
            InvoiceNumber = TrimOptional(invoiceNumber, 64),
            ActualQuantity = MoneyRounding.RoundQuantity(actualQuantity),
            PaidAmount = money.Amount,
            CurrencyCode = money.CurrencyCode,
            AppliedExchangeRate = MoneyRounding.RoundRate(appliedExchangeRate),
            Category = category,
            Notes = TrimOptional(notes, 500),
            CreatedAtUtc = createdAtUtc
        };
    }

    public void Update(
        Guid? projectItemResourceId,
        DateOnly paymentDate,
        Guid? supplierId,
        string? supplierName,
        string? invoiceNumber,
        decimal actualQuantity,
        decimal paidAmount,
        string currencyCode,
        decimal appliedExchangeRate,
        ExecutionExpenseCategory category,
        string? notes,
        DateTimeOffset updatedAtUtc)
    {
        ValidateFields(paymentDate, actualQuantity, paidAmount, appliedExchangeRate, category);
        var money = Money.Create(paidAmount, currencyCode);

        ProjectItemResourceId = projectItemResourceId;
        PaymentDate = paymentDate;
        SupplierId = supplierId;
        SupplierName = TrimOptional(supplierName, 200);
        InvoiceNumber = TrimOptional(invoiceNumber, 64);
        ActualQuantity = MoneyRounding.RoundQuantity(actualQuantity);
        PaidAmount = money.Amount;
        CurrencyCode = money.CurrencyCode;
        AppliedExchangeRate = MoneyRounding.RoundRate(appliedExchangeRate);
        Category = category;
        Notes = TrimOptional(notes, 500);
        UpdatedAtUtc = updatedAtUtc;
    }

    public static ExecutionExpenseCategory ParseCategory(string raw) =>
        raw?.Trim().ToUpperInvariant() switch
        {
            "MATERIAL" => ExecutionExpenseCategory.Material,
            "MANO_DE_OBRA" or "MANODEOBRA" => ExecutionExpenseCategory.ManoDeObra,
            "EQUIPO" => ExecutionExpenseCategory.Equipo,
            "SUBCONTRATO" => ExecutionExpenseCategory.Subcontrato,
            "ITEM_GLOBAL" or "ITEMGLOBAL" => ExecutionExpenseCategory.ItemGlobal,
            _ => throw new ArgumentException(
                $"Categoría de ejecución real no válida: '{raw}'. Use MATERIAL, MANO_DE_OBRA, EQUIPO, SUBCONTRATO o ITEM_GLOBAL.",
                nameof(raw))
        };

    public static string ToCategoryCode(ExecutionExpenseCategory category) => category switch
    {
        ExecutionExpenseCategory.Material => "MATERIAL",
        ExecutionExpenseCategory.ManoDeObra => "MANO_DE_OBRA",
        ExecutionExpenseCategory.Equipo => "EQUIPO",
        ExecutionExpenseCategory.Subcontrato => "SUBCONTRATO",
        ExecutionExpenseCategory.ItemGlobal => "ITEM_GLOBAL",
        _ => "ITEM_GLOBAL"
    };

    private static void ValidateFields(
        DateOnly paymentDate,
        decimal actualQuantity,
        decimal paidAmount,
        decimal appliedExchangeRate,
        ExecutionExpenseCategory category)
    {
        if (paymentDate == default)
        {
            throw new ArgumentException("La fecha de pago es obligatoria.", nameof(paymentDate));
        }

        if (actualQuantity < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(actualQuantity),
                actualQuantity,
                "La cantidad real consumida no puede ser negativa.");
        }

        if (paidAmount <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(paidAmount),
                paidAmount,
                "El monto efectivamente abonado debe ser mayor a cero.");
        }

        if (appliedExchangeRate <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(appliedExchangeRate),
                appliedExchangeRate,
                "El tipo de cambio aplicado a la fecha de pago debe ser mayor a cero.");
        }

        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(nameof(category), category, "Categoría de gasto no válida.");
        }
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

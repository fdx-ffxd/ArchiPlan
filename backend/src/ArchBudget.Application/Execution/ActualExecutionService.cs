using ArchBudget.Application.Common;
using ArchBudget.Application.Projects;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Execution;

public sealed class ActualExecutionService(
    IActualExpenseRepository expenseRepository,
    IProjectRepository projectRepository,
    ITenantContext tenantContext)
{
    public async Task<OperationResult<IReadOnlyList<ActualExecutionExpenseDto>>> GetExpensesAsync(
        Guid projectId,
        Guid? versionId,
        Guid? itemId,
        CancellationToken cancellationToken)
    {
        var list = await expenseRepository.GetExpensesAsync(projectId, versionId, itemId, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success<IReadOnlyList<ActualExecutionExpenseDto>>(
            list.Select(MapExpense).ToList());
    }

    public async Task<OperationResult<ActualExecutionExpenseDto>> CreateExpenseAsync(
        Guid projectId,
        CreateActualExpenseRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, request.BudgetVersionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<ActualExecutionExpenseDto>(
                OperationErrorKind.NotFound,
                "Proyecto o versión de presupuesto no encontrados.");
        }

        var item = version.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .SingleOrDefault(i => i.Id == request.ProjectItemId);
        if (item is null)
        {
            return OperationResult.Failure<ActualExecutionExpenseDto>(
                OperationErrorKind.NotFound,
                "El ítem indicado no pertenece a la versión de presupuesto.");
        }

        if (request.ProjectItemResourceId.HasValue
            && !item.Resources.Any(r => r.Id == request.ProjectItemResourceId.Value))
        {
            return OperationResult.Failure<ActualExecutionExpenseDto>(
                OperationErrorKind.Validation,
                "El insumo del APU indicado no pertenece al ítem seleccionado.");
        }

        var normalizedCurrency = request.CurrencyCode?.Trim().ToUpperInvariant() ?? version.BaseCurrencyCode;
        if (!string.Equals(normalizedCurrency, version.BaseCurrencyCode, StringComparison.Ordinal)
            && !string.Equals(normalizedCurrency, version.SecondaryCurrencyCode, StringComparison.Ordinal))
        {
            return OperationResult.Failure<ActualExecutionExpenseDto>(
                OperationErrorKind.Validation,
                $"La moneda de pago '{normalizedCurrency}' debe coincidir con {version.BaseCurrencyCode} o {version.SecondaryCurrencyCode}.");
        }

        var resolvedRate = request.AppliedExchangeRate.HasValue && request.AppliedExchangeRate.Value > 0m
            ? request.AppliedExchangeRate.Value
            : version.AppliedExchangeRateValue;

        var nowUtc = DateTimeOffset.UtcNow;
        ActualExecutionExpense expense;
        try
        {
            var category = ActualExecutionExpense.ParseCategory(request.Category);
            expense = ActualExecutionExpense.Create(
                version.TenantId!.Value,
                projectId,
                version.Id,
                item.Id,
                request.ProjectItemResourceId,
                request.PaymentDate,
                request.SupplierId,
                request.SupplierName,
                request.InvoiceNumber,
                request.ActualQuantity,
                request.PaidAmount,
                normalizedCurrency,
                resolvedRate,
                category,
                request.Notes,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ActualExecutionExpenseDto>(OperationErrorKind.Validation, ex.Message);
        }

        await expenseRepository.AddAsync(expense, cancellationToken).ConfigureAwait(false);
        await expenseRepository.AddAuditLogAsync(
            AuditLog.Create(
                version.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "ACTUAL_EXPENSE_RECORDED",
                nameof(ActualExecutionExpense),
                expense.Id.ToString(),
                $"Registro pago real ítem {item.Code} ({expense.PaymentDate:yyyy-MM-dd}): {expense.CurrencyCode} {expense.PaidAmount:F4}, cant. {expense.ActualQuantity:F4}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await expenseRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapExpense(expense));
    }

    public async Task<OperationResult<ActualExecutionExpenseDto>> UpdateExpenseAsync(
        Guid projectId,
        Guid expenseId,
        UpdateActualExpenseRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var expense = await expenseRepository.GetByIdAsync(projectId, expenseId, cancellationToken)
            .ConfigureAwait(false);
        if (expense is null)
        {
            return OperationResult.Failure<ActualExecutionExpenseDto>(
                OperationErrorKind.NotFound,
                "Registro de pago real no encontrado.");
        }

        var version = await projectRepository.GetVersionWithTreeAsync(projectId, expense.BudgetVersionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<ActualExecutionExpenseDto>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto asociada no encontrada.");
        }

        if (request.ProjectItemResourceId.HasValue)
        {
            var item = version.Chapters
                .SelectMany(c => c.SubChapters)
                .SelectMany(s => s.Items)
                .SingleOrDefault(i => i.Id == expense.ProjectItemId);

            if (item is null || !item.Resources.Any(r => r.Id == request.ProjectItemResourceId.Value))
            {
                return OperationResult.Failure<ActualExecutionExpenseDto>(
                    OperationErrorKind.Validation,
                    "El insumo del APU indicado no pertenece al ítem asociado.");
            }
        }

        var normalizedCurrency = request.CurrencyCode?.Trim().ToUpperInvariant() ?? version.BaseCurrencyCode;
        if (!string.Equals(normalizedCurrency, version.BaseCurrencyCode, StringComparison.Ordinal)
            && !string.Equals(normalizedCurrency, version.SecondaryCurrencyCode, StringComparison.Ordinal))
        {
            return OperationResult.Failure<ActualExecutionExpenseDto>(
                OperationErrorKind.Validation,
                $"La moneda de pago '{normalizedCurrency}' debe coincidir con {version.BaseCurrencyCode} o {version.SecondaryCurrencyCode}.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            var category = ActualExecutionExpense.ParseCategory(request.Category);
            expense.Update(
                request.ProjectItemResourceId,
                request.PaymentDate,
                request.SupplierId,
                request.SupplierName,
                request.InvoiceNumber,
                request.ActualQuantity,
                request.PaidAmount,
                normalizedCurrency,
                request.AppliedExchangeRate,
                category,
                request.Notes,
                nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<ActualExecutionExpenseDto>(OperationErrorKind.Validation, ex.Message);
        }

        await expenseRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success(MapExpense(expense));
    }

    public async Task<OperationResult<bool>> DeleteExpenseAsync(
        Guid projectId,
        Guid expenseId,
        CancellationToken cancellationToken)
    {
        var expense = await expenseRepository.GetByIdAsync(projectId, expenseId, cancellationToken)
            .ConfigureAwait(false);
        if (expense is null)
        {
            return OperationResult.Failure<bool>(
                OperationErrorKind.NotFound,
                "Registro de pago real no encontrado.");
        }

        expenseRepository.Remove(expense);
        await expenseRepository.AddAuditLogAsync(
            AuditLog.Create(
                expense.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "ACTUAL_EXPENSE_DELETED",
                nameof(ActualExecutionExpense),
                expenseId.ToString(),
                $"Eliminación de pago real ({expense.CurrencyCode} {expense.PaidAmount:F4}, fecha {expense.PaymentDate:yyyy-MM-dd}).",
                DateTimeOffset.UtcNow),
            cancellationToken).ConfigureAwait(false);
        await expenseRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(true);
    }

    public async Task<OperationResult<ProjectVarianceReportDto>> GetVarianceReportAsync(
        Guid projectId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var version = await projectRepository.GetVersionWithTreeAsync(projectId, versionId, cancellationToken)
            .ConfigureAwait(false);
        if (version is null)
        {
            return OperationResult.Failure<ProjectVarianceReportDto>(
                OperationErrorKind.NotFound,
                "Versión de presupuesto no encontrada.");
        }

        return await GetVarianceReportFromVersionAsync(version, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<OperationResult<ProjectVarianceReportDto>> GetVarianceReportFromVersionAsync(
        BudgetVersion version,
        CancellationToken cancellationToken)
    {
        var expenses = await expenseRepository.GetExpensesAsync(version.ProjectId, version.Id, null, cancellationToken)
            .ConfigureAwait(false);

        var report = VarianceAndWasteCalculator.Calculate(version, expenses);
        return OperationResult.Success(MapReport(report));
    }

    private static ActualExecutionExpenseDto MapExpense(ActualExecutionExpense e) =>
        new(
            e.Id,
            e.ProjectId,
            e.BudgetVersionId,
            e.ProjectItemId,
            e.ProjectItemResourceId,
            e.PaymentDate,
            e.SupplierId,
            e.SupplierName,
            e.InvoiceNumber,
            e.ActualQuantity,
            e.PaidAmount,
            e.CurrencyCode,
            e.AppliedExchangeRate,
            ActualExecutionExpense.ToCategoryCode(e.Category),
            e.Notes,
            e.CreatedAtUtc);

    private static ResourceWasteVarianceDto MapWaste(ResourceWasteVariance w) =>
        new(
            w.ItemId,
            w.ItemCode,
            w.ResourceId,
            w.ResourceCode,
            w.ResourceType.ToString(),
            w.ResourceName,
            w.Unit,
            w.TheoreticalNetQuantity,
            w.TheoreticalWasteQuantity,
            w.TheoreticalGrossQuantity,
            w.TheoreticalWastePercent,
            w.ActualConsumedQuantity,
            w.ActualWasteQuantity,
            w.ActualWastePercent,
            w.ExcessWasteDeviation,
            w.BudgetedUnitPriceBase,
            w.ActualUnitPriceBase,
            w.BudgetedResourceCostPrimary,
            w.ActualPaidResourcePrimary,
            w.ExcessWasteEconomicImpactPrimary,
            w.ExcessWasteEconomicImpactSecondary);

    private static ProjectVarianceReportDto MapReport(ProjectVarianceReport r) =>
        new(
            r.ProjectId,
            r.BudgetVersionId,
            r.VersionCode,
            r.Status switch
            {
                BudgetVersionStatus.Draft => "BORRADOR",
                BudgetVersionStatus.Issued => "EMITIDO",
                BudgetVersionStatus.Frozen => "CONGELADO",
                _ => "BORRADOR"
            },
            r.BaseCurrencyCode,
            r.SecondaryCurrencyCode,
            r.AppliedExchangeRateValue,
            r.AppliedExchangeRateDate,
            r.BudgetedTotalPrimary,
            r.BudgetedTotalSecondary,
            r.ActualPaidTotalPrimary,
            r.ActualPaidTotalSecondary,
            r.EconomicVariancePrimary,
            r.EconomicVarianceSecondary,
            r.EconomicVariancePercent,
            r.VarianceStatus,
            r.TotalExcessWasteImpactPrimary,
            r.TotalExcessWasteImpactSecondary,
            r.TotalExpensesCount,
            r.Chapters.Select(c => new ChapterVarianceDto(
                c.ChapterId,
                c.Code,
                c.Name,
                c.BudgetedAmountPrimary,
                c.BudgetedAmountSecondary,
                c.ActualPaidAmountPrimary,
                c.ActualPaidAmountSecondary,
                c.EconomicVariancePrimary,
                c.EconomicVarianceSecondary,
                c.EconomicVariancePercent,
                c.VarianceStatus,
                c.SubChapters.Select(s => new SubChapterVarianceDto(
                    s.SubChapterId,
                    s.Code,
                    s.Name,
                    s.BudgetedAmountPrimary,
                    s.BudgetedAmountSecondary,
                    s.ActualPaidAmountPrimary,
                    s.ActualPaidAmountSecondary,
                    s.EconomicVariancePrimary,
                    s.EconomicVarianceSecondary,
                    s.EconomicVariancePercent,
                    s.VarianceStatus,
                    s.Items.Select(i => new ItemVarianceDto(
                        i.ItemId,
                        i.Code,
                        i.Name,
                        i.Unit,
                        i.TakeoffQuantity,
                        i.BudgetedAmountPrimary,
                        i.BudgetedAmountSecondary,
                        i.ActualPaidAmountPrimary,
                        i.ActualPaidAmountSecondary,
                        i.EconomicVariancePrimary,
                        i.EconomicVarianceSecondary,
                        i.EconomicVariancePercent,
                        i.VarianceStatus,
                        i.ExpenseCount,
                        i.ResourceWasteVariances.Select(MapWaste).ToList())).ToList())).ToList())).ToList(),
            r.AllResourceWasteVariances.Select(MapWaste).ToList());
}

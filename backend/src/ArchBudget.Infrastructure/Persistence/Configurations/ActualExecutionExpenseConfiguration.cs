using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class ActualExecutionExpenseConfiguration : IEntityTypeConfiguration<ActualExecutionExpense>
{
    public void Configure(EntityTypeBuilder<ActualExecutionExpense> builder)
    {
        builder.ToTable("actual_execution_expenses");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(x => x.ProjectId).HasColumnName("project_id").IsRequired();
        builder.Property(x => x.BudgetVersionId).HasColumnName("budget_version_id").IsRequired();
        builder.Property(x => x.ProjectItemId).HasColumnName("project_item_id").IsRequired();
        builder.Property(x => x.ProjectItemResourceId).HasColumnName("project_item_resource_id");
        builder.Property(x => x.PaymentDate).HasColumnName("payment_date").IsRequired();
        builder.Property(x => x.SupplierId).HasColumnName("supplier_id");
        builder.Property(x => x.SupplierName).HasColumnName("supplier_name").HasMaxLength(200);
        builder.Property(x => x.InvoiceNumber).HasColumnName("invoice_number").HasMaxLength(64);
        builder.Property(x => x.ActualQuantity).HasColumnName("actual_quantity").IsRequired();
        builder.Property(x => x.PaidAmount).HasColumnName("paid_amount").IsRequired();
        builder.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        builder.Property(x => x.AppliedExchangeRate).HasColumnName("applied_exchange_rate").HasRatePrecision().IsRequired();
        builder.Property(x => x.Category).HasColumnName("category").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");

        builder.HasIndex(x => new { x.ProjectId, x.BudgetVersionId });
        builder.HasIndex(x => x.ProjectItemId);
        builder.HasIndex(x => x.TenantId);
    }
}

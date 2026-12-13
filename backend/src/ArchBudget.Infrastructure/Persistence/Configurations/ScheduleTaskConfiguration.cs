using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ArchBudget.Infrastructure.Persistence.Configurations;

internal sealed class ScheduleTaskConfiguration
    : IEntityTypeConfiguration<ScheduleTask>,
      IEntityTypeConfiguration<ScheduleTaskDependency>,
      IEntityTypeConfiguration<ProjectWorkHoliday>,
      IEntityTypeConfiguration<CatalogChapterDependency>,
      IEntityTypeConfiguration<CatalogItemDependency>
{
    public void Configure(EntityTypeBuilder<ScheduleTask> builder)
    {
        builder.ToTable("schedule_tasks");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.TaskCode)
            .HasMaxLength(24)
            .IsRequired();

        builder.Property(t => t.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(t => t.TaskLevel)
            .HasColumnName("task_level")
            .HasConversion(
                v => v.ToCode(),
                v => ScheduleEnumConversions.ParseTaskLevel(v))
            .HasMaxLength(24)
            .HasDefaultValue(ScheduleTaskLevel.Item)
            .IsRequired();

        builder.Property(t => t.ParentSummaryTaskId)
            .HasColumnName("parent_summary_task_id");

        builder.Property(t => t.AssignedOfficials)
            .HasColumnName("assigned_officials")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(t => t.AssignedHelpers)
            .HasColumnName("assigned_helpers")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(t => t.RawDurationDays)
            .HasColumnName("raw_duration_days")
            .HasRatePrecision()
            .HasDefaultValue(0.000000m)
            .IsRequired();

        builder.Property(t => t.ScheduledDurationDays)
            .HasColumnName("scheduled_duration_days")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(t => t.RoundingRemainderDays)
            .HasColumnName("rounding_remainder_days")
            .HasRatePrecision()
            .HasDefaultValue(0.000000m)
            .IsRequired();

        builder.Property(t => t.EarlyStartWorkDay)
            .HasColumnName("early_start_work_day")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(t => t.EarlyFinishWorkDay)
            .HasColumnName("early_finish_work_day")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(t => t.LateStartWorkDay)
            .HasColumnName("late_start_work_day")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(t => t.LateFinishWorkDay)
            .HasColumnName("late_finish_work_day")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(t => t.TotalFloatDays)
            .HasColumnName("total_float_days")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(t => t.FreeFloatDays)
            .HasColumnName("free_float_days")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(t => t.IsCritical)
            .HasColumnName("is_critical")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(t => t.IsManualDateOverride)
            .HasColumnName("is_manual_date_override")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(t => t.ProgressPercent)
            .HasPrecision(18, 4)
            .HasColumnType("numeric(18,4)");

        builder.HasOne(t => t.ParentSummaryTask)
            .WithMany()
            .HasForeignKey(t => t.ParentSummaryTaskId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(t => t.Dependencies)
            .WithOne(d => d.Task)
            .HasForeignKey(d => d.TaskId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(t => t.TenantId);
        builder.HasIndex(t => new { t.ProjectId, t.BudgetVersionId });
        builder.HasIndex(t => new { t.BudgetVersionId, t.TaskCode }).IsUnique();
        builder.HasIndex(t => t.ParentSummaryTaskId);
    }

    public void Configure(EntityTypeBuilder<ScheduleTaskDependency> builder)
    {
        builder.ToTable("schedule_task_dependencies");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(d => d.TaskId).HasColumnName("task_id").IsRequired();
        builder.Property(d => d.PredecessorTaskId).HasColumnName("predecessor_task_id").IsRequired();
        builder.Property(d => d.DependencyType)
            .HasColumnName("dependency_type")
            .HasConversion(
                v => v.ToCode(),
                v => ScheduleEnumConversions.ParseDependencyType(v))
            .HasMaxLength(8)
            .HasDefaultValue(ScheduleDependencyType.FS)
            .IsRequired();
        builder.Property(d => d.LagDays).HasColumnName("lag_days").HasDefaultValue(0).IsRequired();
        builder.Property(d => d.IsFromTemplate).HasColumnName("is_from_template").HasDefaultValue(false).IsRequired();
        builder.Property(d => d.IsManualOverride).HasColumnName("is_manual_override").HasDefaultValue(false).IsRequired();

        builder.HasOne(d => d.PredecessorTask)
            .WithMany()
            .HasForeignKey(d => d.PredecessorTaskId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.TaskId, d.PredecessorTaskId }).IsUnique();
        builder.HasIndex(d => d.PredecessorTaskId);
        builder.HasIndex(d => d.TenantId);
    }

    public void Configure(EntityTypeBuilder<ProjectWorkHoliday> builder)
    {
        builder.ToTable("project_work_holidays");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(h => h.ProjectId).HasColumnName("project_id").IsRequired();
        builder.Property(h => h.HolidayDate).HasColumnName("holiday_date").IsRequired();
        builder.Property(h => h.Description).HasColumnName("description").HasMaxLength(200).IsRequired();

        builder.HasIndex(h => new { h.ProjectId, h.HolidayDate }).IsUnique();
        builder.HasIndex(h => h.TenantId);
    }

    public void Configure(EntityTypeBuilder<CatalogChapterDependency> builder)
    {
        builder.ToTable("catalog_chapter_dependencies");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.TenantId).HasColumnName("tenant_id");
        builder.Property(d => d.TemplateId).HasColumnName("template_id").IsRequired();
        builder.Property(d => d.ChapterCode).HasColumnName("chapter_code").HasMaxLength(16).IsRequired();
        builder.Property(d => d.PredecessorChapterCode).HasColumnName("predecessor_chapter_code").HasMaxLength(16).IsRequired();
        builder.Property(d => d.DependencyType)
            .HasColumnName("dependency_type")
            .HasConversion(
                v => v.ToCode(),
                v => ScheduleEnumConversions.ParseDependencyType(v))
            .HasMaxLength(8)
            .HasDefaultValue(ScheduleDependencyType.FS)
            .IsRequired();
        builder.Property(d => d.LagDays).HasColumnName("lag_days").HasDefaultValue(0).IsRequired();
        builder.Property(d => d.Reason).HasColumnName("reason").HasMaxLength(500).HasDefaultValue("").IsRequired();

        builder.HasOne(d => d.Template)
            .WithMany()
            .HasForeignKey(d => d.TemplateId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(d => new { d.TemplateId, d.ChapterCode, d.PredecessorChapterCode }).IsUnique();
        builder.HasIndex(d => d.TenantId);
    }

    public void Configure(EntityTypeBuilder<CatalogItemDependency> builder)
    {
        builder.ToTable("catalog_item_dependencies");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.TenantId).HasColumnName("tenant_id");
        builder.Property(d => d.TemplateId).HasColumnName("template_id").IsRequired();
        builder.Property(d => d.ItemCode).HasColumnName("item_code").HasMaxLength(24).IsRequired();
        builder.Property(d => d.PredecessorItemCode).HasColumnName("predecessor_item_code").HasMaxLength(24).IsRequired();
        builder.Property(d => d.DependencyType)
            .HasColumnName("dependency_type")
            .HasConversion(
                v => v.ToCode(),
                v => ScheduleEnumConversions.ParseDependencyType(v))
            .HasMaxLength(8)
            .HasDefaultValue(ScheduleDependencyType.FS)
            .IsRequired();
        builder.Property(d => d.LagDays).HasColumnName("lag_days").HasDefaultValue(0).IsRequired();

        builder.HasOne(d => d.Template)
            .WithMany()
            .HasForeignKey(d => d.TemplateId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(d => new { d.TemplateId, d.ItemCode, d.PredecessorItemCode }).IsUnique();
        builder.HasIndex(d => d.TenantId);
    }
}

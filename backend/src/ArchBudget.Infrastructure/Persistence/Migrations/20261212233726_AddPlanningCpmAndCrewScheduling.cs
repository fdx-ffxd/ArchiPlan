using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArchBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanningCpmAndCrewScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "parent_summary_task_id",
                table: "schedule_tasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "assigned_helpers",
                table: "schedule_tasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "assigned_officials",
                table: "schedule_tasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "early_finish_work_day",
                table: "schedule_tasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "early_start_work_day",
                table: "schedule_tasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "free_float_days",
                table: "schedule_tasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_critical",
                table: "schedule_tasks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_manual_date_override",
                table: "schedule_tasks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "late_finish_work_day",
                table: "schedule_tasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "late_start_work_day",
                table: "schedule_tasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "raw_duration_days",
                table: "schedule_tasks",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0.000000m);

            migrationBuilder.AddColumn<decimal>(
                name: "rounding_remainder_days",
                table: "schedule_tasks",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0.000000m);

            migrationBuilder.AddColumn<int>(
                name: "scheduled_duration_days",
                table: "schedule_tasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "task_level",
                table: "schedule_tasks",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "ITEM");

            migrationBuilder.AddColumn<int>(
                name: "total_float_days",
                table: "schedule_tasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "default_helpers",
                table: "project_items",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "default_officials",
                table: "project_items",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<decimal>(
                name: "helper_hours_per_unit",
                table: "project_items",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0.000000m);

            migrationBuilder.AddColumn<decimal>(
                name: "official_hours_per_unit",
                table: "project_items",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0.000000m);

            migrationBuilder.AddColumn<string>(
                name: "productivity_source_reference",
                table: "project_items",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "recommended_max_crews",
                table: "project_items",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "technical_lag_days",
                table: "project_items",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "default_helpers",
                table: "catalog_items",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "default_officials",
                table: "catalog_items",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<decimal>(
                name: "helper_hours_per_unit",
                table: "catalog_items",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0.000000m);

            migrationBuilder.AddColumn<decimal>(
                name: "official_hours_per_unit",
                table: "catalog_items",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0.000000m);

            migrationBuilder.AddColumn<string>(
                name: "productivity_source_reference",
                table: "catalog_items",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "recommended_max_crews",
                table: "catalog_items",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "technical_lag_days",
                table: "catalog_items",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "include_saturdays",
                table: "budget_versions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "project_start_date",
                table: "budget_versions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "workday_hours",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 8.0000m);

            migrationBuilder.CreateTable(
                name: "catalog_chapter_dependencies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chapter_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    predecessor_chapter_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    dependency_type = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, defaultValue: "FS"),
                    lag_days = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: "")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_chapter_dependencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_catalog_chapter_dependencies_catalog_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "catalog_templates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "catalog_item_dependencies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    predecessor_item_code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    dependency_type = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, defaultValue: "FS"),
                    lag_days = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_item_dependencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_catalog_item_dependencies_catalog_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "catalog_templates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "project_work_holidays",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    holiday_date = table.Column<DateOnly>(type: "date", nullable: false),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_work_holidays", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "schedule_task_dependencies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    task_id = table.Column<Guid>(type: "uuid", nullable: false),
                    predecessor_task_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dependency_type = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, defaultValue: "FS"),
                    lag_days = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    is_from_template = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_manual_override = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedule_task_dependencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_schedule_task_dependencies_schedule_tasks_predecessor_task_~",
                        column: x => x.predecessor_task_id,
                        principalTable: "schedule_tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_schedule_task_dependencies_schedule_tasks_task_id",
                        column: x => x.task_id,
                        principalTable: "schedule_tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_schedule_tasks_parent_summary_task_id",
                table: "schedule_tasks",
                column: "parent_summary_task_id");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_chapter_dependencies_template_id_chapter_code_prede~",
                table: "catalog_chapter_dependencies",
                columns: new[] { "template_id", "chapter_code", "predecessor_chapter_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_catalog_chapter_dependencies_tenant_id",
                table: "catalog_chapter_dependencies",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_item_dependencies_template_id_item_code_predecessor~",
                table: "catalog_item_dependencies",
                columns: new[] { "template_id", "item_code", "predecessor_item_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_catalog_item_dependencies_tenant_id",
                table: "catalog_item_dependencies",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_work_holidays_project_id_holiday_date",
                table: "project_work_holidays",
                columns: new[] { "project_id", "holiday_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_project_work_holidays_tenant_id",
                table: "project_work_holidays",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_task_dependencies_predecessor_task_id",
                table: "schedule_task_dependencies",
                column: "predecessor_task_id");

            migrationBuilder.CreateIndex(
                name: "IX_schedule_task_dependencies_task_id_predecessor_task_id",
                table: "schedule_task_dependencies",
                columns: new[] { "task_id", "predecessor_task_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_schedule_task_dependencies_tenant_id",
                table: "schedule_task_dependencies",
                column: "tenant_id");

            migrationBuilder.AddForeignKey(
                name: "FK_schedule_tasks_schedule_tasks_parent_summary_task_id",
                table: "schedule_tasks",
                column: "parent_summary_task_id",
                principalTable: "schedule_tasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql(
                """
                INSERT INTO schedule_task_dependencies ("Id", tenant_id, task_id, predecessor_task_id, dependency_type, lag_days, is_from_template, is_manual_override)
                SELECT gen_random_uuid(), "TenantId", "Id", "PredecessorTaskId", 'FS', 0, FALSE, TRUE
                FROM schedule_tasks
                WHERE "PredecessorTaskId" IS NOT NULL
                  AND "TenantId" IS NOT NULL
                  AND "PredecessorTaskId" <> "Id"
                  AND EXISTS (SELECT 1 FROM schedule_tasks p WHERE p."Id" = schedule_tasks."PredecessorTaskId")
                ON CONFLICT (task_id, predecessor_task_id) DO NOTHING;
                """);

            migrationBuilder.DropColumn(
                name: "PredecessorTaskId",
                table: "schedule_tasks");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_schedule_tasks_schedule_tasks_parent_summary_task_id",
                table: "schedule_tasks");

            migrationBuilder.DropTable(
                name: "catalog_chapter_dependencies");

            migrationBuilder.DropTable(
                name: "catalog_item_dependencies");

            migrationBuilder.DropTable(
                name: "project_work_holidays");

            migrationBuilder.DropTable(
                name: "schedule_task_dependencies");

            migrationBuilder.DropIndex(
                name: "IX_schedule_tasks_parent_summary_task_id",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "assigned_helpers",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "assigned_officials",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "early_finish_work_day",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "early_start_work_day",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "free_float_days",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "is_critical",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "is_manual_date_override",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "late_finish_work_day",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "late_start_work_day",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "raw_duration_days",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "rounding_remainder_days",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "scheduled_duration_days",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "task_level",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "total_float_days",
                table: "schedule_tasks");

            migrationBuilder.DropColumn(
                name: "default_helpers",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "default_officials",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "helper_hours_per_unit",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "official_hours_per_unit",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "productivity_source_reference",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "recommended_max_crews",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "technical_lag_days",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "default_helpers",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "default_officials",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "helper_hours_per_unit",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "official_hours_per_unit",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "productivity_source_reference",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "recommended_max_crews",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "technical_lag_days",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "include_saturdays",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "project_start_date",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "workday_hours",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "parent_summary_task_id",
                table: "schedule_tasks");

            migrationBuilder.AddColumn<Guid>(
                name: "PredecessorTaskId",
                table: "schedule_tasks",
                type: "uuid",
                nullable: true);
        }
    }
}

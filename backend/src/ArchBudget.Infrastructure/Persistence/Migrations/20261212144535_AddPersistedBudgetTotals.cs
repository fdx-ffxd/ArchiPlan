using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArchBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPersistedBudgetTotals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "direct_total",
                table: "project_subchapters",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "direct_total",
                table: "project_items",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "direct_unit_cost",
                table: "project_items",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "equipment_unit_cost",
                table: "project_items",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "labor_unit_cost",
                table: "project_items",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "materials_unit_cost",
                table: "project_items",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "subcontract_unit_cost",
                table: "project_items",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "effective_quantity",
                table: "project_item_resources",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "line_direct_cost",
                table: "project_item_resources",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "direct_total",
                table: "project_chapters",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "direct_total",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "equipment_direct_total",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "labor_direct_total",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "materials_direct_total",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "subcontract_direct_total",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "direct_total",
                table: "project_subchapters");

            migrationBuilder.DropColumn(
                name: "direct_total",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "direct_unit_cost",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "equipment_unit_cost",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "labor_unit_cost",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "materials_unit_cost",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "subcontract_unit_cost",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "effective_quantity",
                table: "project_item_resources");

            migrationBuilder.DropColumn(
                name: "line_direct_cost",
                table: "project_item_resources");

            migrationBuilder.DropColumn(
                name: "direct_total",
                table: "project_chapters");

            migrationBuilder.DropColumn(
                name: "direct_total",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "equipment_direct_total",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "labor_direct_total",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "materials_direct_total",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "subcontract_direct_total",
                table: "budget_versions");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArchBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLaborConditioningFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "crew_composition",
                table: "project_items",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "labor_conditioning_factor",
                table: "project_items",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 1.000000m);

            migrationBuilder.AddColumn<string>(
                name: "labor_conditioning_notes",
                table: "project_items",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "labor_trade",
                table: "project_items",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "ALBANILERIA");

            migrationBuilder.AddColumn<string>(
                name: "required_equipment_notes",
                table: "project_items",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "source_reference_code",
                table: "project_items",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "standard_labor_hours_per_unit",
                table: "project_items",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0.000000m);

            migrationBuilder.AddColumn<string>(
                name: "crew_composition",
                table: "catalog_items",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "labor_conditioning_factor",
                table: "catalog_items",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 1.000000m);

            migrationBuilder.AddColumn<string>(
                name: "labor_conditioning_notes",
                table: "catalog_items",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "labor_trade",
                table: "catalog_items",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "ALBANILERIA");

            migrationBuilder.AddColumn<string>(
                name: "required_equipment_notes",
                table: "catalog_items",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "source_reference_code",
                table: "catalog_items",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "standard_labor_hours_per_unit",
                table: "catalog_items",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0.000000m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "crew_composition",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "labor_conditioning_factor",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "labor_conditioning_notes",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "labor_trade",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "required_equipment_notes",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "source_reference_code",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "standard_labor_hours_per_unit",
                table: "project_items");

            migrationBuilder.DropColumn(
                name: "crew_composition",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "labor_conditioning_factor",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "labor_conditioning_notes",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "labor_trade",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "required_equipment_notes",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "source_reference_code",
                table: "catalog_items");

            migrationBuilder.DropColumn(
                name: "standard_labor_hours_per_unit",
                table: "catalog_items");
        }
    }
}

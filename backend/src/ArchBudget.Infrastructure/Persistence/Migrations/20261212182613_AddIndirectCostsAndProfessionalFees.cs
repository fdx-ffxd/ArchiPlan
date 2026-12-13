using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArchBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIndirectCostsAndProfessionalFees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "grand_total_primary",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "grand_total_secondary",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "indirect_total_primary",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "indirect_total_secondary",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "indirect_cost_items",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    budget_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    calculation_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    application_order = table.Column<int>(type: "integer", nullable: false),
                    calculated_amount_primary = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    calculated_amount_secondary = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_indirect_cost_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_indirect_cost_items_budget_versions_budget_version_id",
                        column: x => x.budget_version_id,
                        principalTable: "budget_versions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "professional_fee_configs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    budget_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fee_mode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    fee_base = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    fee_value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    pension_contribution_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    pension_contribution_value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    college_contribution_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    college_contribution_value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    client_global_indirect_label = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    show_fees_and_contributions_in_client_view = table.Column<bool>(type: "boolean", nullable: false),
                    calculated_fees_primary = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    calculated_fees_secondary = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    calculated_pension_primary = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    calculated_pension_secondary = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    calculated_college_primary = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    calculated_college_secondary = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_professional_fee_configs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_professional_fee_configs_budget_versions_budget_version_id",
                        column: x => x.budget_version_id,
                        principalTable: "budget_versions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_indirect_cost_items_budget_version_id_code",
                table: "indirect_cost_items",
                columns: new[] { "budget_version_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_indirect_cost_items_tenant_id",
                table: "indirect_cost_items",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_professional_fee_configs_budget_version_id",
                table: "professional_fee_configs",
                column: "budget_version_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_professional_fee_configs_tenant_id",
                table: "professional_fee_configs",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "indirect_cost_items");

            migrationBuilder.DropTable(
                name: "professional_fee_configs");

            migrationBuilder.DropColumn(
                name: "grand_total_primary",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "grand_total_secondary",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "indirect_total_primary",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "indirect_total_secondary",
                table: "budget_versions");
        }
    }
}

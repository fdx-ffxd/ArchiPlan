using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArchBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExchangeRatesAndPriceIndices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "applied_exchange_rate_date",
                table: "budget_versions",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<string>(
                name: "applied_exchange_rate_source_note",
                table: "budget_versions",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "applied_exchange_rate_type",
                table: "budget_versions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "applied_exchange_rate_value",
                table: "budget_versions",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "direct_total_secondary",
                table: "budget_versions",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "exchange_rate_id",
                table: "budget_versions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "exchange_rates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    base_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    quote_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    effective_date = table.Column<DateOnly>(type: "date", nullable: false),
                    rate = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    rate_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    source_note = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exchange_rates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "price_index_records",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    index_type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    period_year = table.Column<int>(type: "integer", nullable: false),
                    period_month = table.Column<int>(type: "integer", nullable: false),
                    index_value = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    monthly_variation_percent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    source = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_index_records", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_budget_versions_exchange_rate_id",
                table: "budget_versions",
                column: "exchange_rate_id");

            migrationBuilder.CreateIndex(
                name: "IX_exchange_rates_effective_date",
                table: "exchange_rates",
                column: "effective_date");

            migrationBuilder.CreateIndex(
                name: "IX_exchange_rates_tenant_id_base_currency_quote_currency_effec~",
                table: "exchange_rates",
                columns: new[] { "tenant_id", "base_currency", "quote_currency", "effective_date", "rate_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_price_index_records_index_type_period_year_period_month",
                table: "price_index_records",
                columns: new[] { "index_type", "period_year", "period_month" });

            migrationBuilder.CreateIndex(
                name: "IX_price_index_records_tenant_id_index_type_period_year_period~",
                table: "price_index_records",
                columns: new[] { "tenant_id", "index_type", "period_year", "period_month" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_budget_versions_exchange_rates_exchange_rate_id",
                table: "budget_versions",
                column: "exchange_rate_id",
                principalTable: "exchange_rates",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_budget_versions_exchange_rates_exchange_rate_id",
                table: "budget_versions");

            migrationBuilder.DropTable(
                name: "exchange_rates");

            migrationBuilder.DropTable(
                name: "price_index_records");

            migrationBuilder.DropIndex(
                name: "IX_budget_versions_exchange_rate_id",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "applied_exchange_rate_date",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "applied_exchange_rate_source_note",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "applied_exchange_rate_type",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "applied_exchange_rate_value",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "direct_total_secondary",
                table: "budget_versions");

            migrationBuilder.DropColumn(
                name: "exchange_rate_id",
                table: "budget_versions");
        }
    }
}

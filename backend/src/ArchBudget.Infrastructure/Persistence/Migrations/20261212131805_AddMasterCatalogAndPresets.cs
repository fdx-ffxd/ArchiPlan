using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArchBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMasterCatalogAndPresets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "catalog_resources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    effective_date = table.Column<DateOnly>(type: "date", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_resources", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "catalog_templates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    typology = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    is_system_preset = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_templates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "catalog_chapters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_chapters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_catalog_chapters_catalog_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "catalog_templates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "catalog_subchapters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    chapter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_subchapters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_catalog_subchapters_catalog_chapters_chapter_id",
                        column: x => x.chapter_id,
                        principalTable: "catalog_chapters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "catalog_items",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subchapter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    technical_description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_catalog_items_catalog_subchapters_subchapter_id",
                        column: x => x.subchapter_id,
                        principalTable: "catalog_subchapters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "catalog_item_resources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    catalog_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    catalog_resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    yield = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    waste_percentage = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_item_resources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_catalog_item_resources_catalog_items_catalog_item_id",
                        column: x => x.catalog_item_id,
                        principalTable: "catalog_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_catalog_item_resources_catalog_resources_catalog_resource_id",
                        column: x => x.catalog_resource_id,
                        principalTable: "catalog_resources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_catalog_chapters_template_id_code",
                table: "catalog_chapters",
                columns: new[] { "template_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_catalog_chapters_tenant_id",
                table: "catalog_chapters",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_item_resources_catalog_item_id_catalog_resource_id",
                table: "catalog_item_resources",
                columns: new[] { "catalog_item_id", "catalog_resource_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_catalog_item_resources_catalog_resource_id",
                table: "catalog_item_resources",
                column: "catalog_resource_id");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_item_resources_tenant_id",
                table: "catalog_item_resources",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_items_subchapter_id_code",
                table: "catalog_items",
                columns: new[] { "subchapter_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_catalog_items_tenant_id",
                table: "catalog_items",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_resources_code",
                table: "catalog_resources",
                column: "code");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_resources_tenant_id_code",
                table: "catalog_resources",
                columns: new[] { "tenant_id", "code" });

            migrationBuilder.CreateIndex(
                name: "IX_catalog_subchapters_chapter_id_code",
                table: "catalog_subchapters",
                columns: new[] { "chapter_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_catalog_subchapters_tenant_id",
                table: "catalog_subchapters",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_catalog_templates_tenant_id_code",
                table: "catalog_templates",
                columns: new[] { "tenant_id", "code" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "catalog_item_resources");

            migrationBuilder.DropTable(
                name: "catalog_items");

            migrationBuilder.DropTable(
                name: "catalog_resources");

            migrationBuilder.DropTable(
                name: "catalog_subchapters");

            migrationBuilder.DropTable(
                name: "catalog_chapters");

            migrationBuilder.DropTable(
                name: "catalog_templates");
        }
    }
}

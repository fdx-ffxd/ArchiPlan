using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArchBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectsStudioAndVersioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "projects",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    covered_area_m2 = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    semi_covered_area_m2 = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    client_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    client_tax_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    client_address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    client_contact = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    execution_term_days = table.Column<int>(type: "integer", nullable: false),
                    offer_validity_days = table.Column<int>(type: "integer", nullable: false),
                    payment_terms = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: false),
                    exclusions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    technical_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_projects", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "studio_profiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    studio_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    professional_license = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    phone = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    logo_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    logo_content_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    logo_storage_path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    default_payment_terms = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    default_exclusions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    default_footer_text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_studio_profiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "budget_versions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    version_code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    base_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    issued_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    base_currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    secondary_currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    frozen_hash_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_budget_versions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_budget_versions_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "project_chapters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    budget_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_catalog_chapter_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_chapters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_project_chapters_budget_versions_budget_version_id",
                        column: x => x.budget_version_id,
                        principalTable: "budget_versions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "project_subchapters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_chapter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_catalog_subchapter_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_subchapters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_project_subchapters_project_chapters_project_chapter_id",
                        column: x => x.project_chapter_id,
                        principalTable: "project_chapters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "project_items",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_subchapter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_catalog_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    technical_description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_project_items_project_subchapters_project_subchapter_id",
                        column: x => x.project_subchapter_id,
                        principalTable: "project_subchapters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "project_item_resources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_catalog_resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource_code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    resource_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    resource_name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    yield = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    waste_percentage = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_item_resources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_project_item_resources_project_items_project_item_id",
                        column: x => x.project_item_id,
                        principalTable: "project_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_budget_versions_project_id_version_code",
                table: "budget_versions",
                columns: new[] { "project_id", "version_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_budget_versions_tenant_id",
                table: "budget_versions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_chapters_budget_version_id_code",
                table: "project_chapters",
                columns: new[] { "budget_version_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_project_chapters_tenant_id",
                table: "project_chapters",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_item_resources_project_item_id_resource_code",
                table: "project_item_resources",
                columns: new[] { "project_item_id", "resource_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_project_item_resources_tenant_id",
                table: "project_item_resources",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_items_project_subchapter_id_code",
                table: "project_items",
                columns: new[] { "project_subchapter_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_project_items_tenant_id",
                table: "project_items",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_subchapters_project_chapter_id_code",
                table: "project_subchapters",
                columns: new[] { "project_chapter_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_project_subchapters_tenant_id",
                table: "project_subchapters",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_projects_tenant_id_code",
                table: "projects",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_studio_profiles_tenant_id",
                table: "studio_profiles",
                column: "tenant_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "project_item_resources");

            migrationBuilder.DropTable(
                name: "studio_profiles");

            migrationBuilder.DropTable(
                name: "project_items");

            migrationBuilder.DropTable(
                name: "project_subchapters");

            migrationBuilder.DropTable(
                name: "project_chapters");

            migrationBuilder.DropTable(
                name: "budget_versions");

            migrationBuilder.DropTable(
                name: "projects");
        }
    }
}

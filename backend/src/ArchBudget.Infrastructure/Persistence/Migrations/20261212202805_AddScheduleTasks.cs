using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArchBudget.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduleTasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "schedule_tasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    BudgetVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectChapterId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectSubChapterId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaskCode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DurationDays = table.Column<int>(type: "integer", nullable: false),
                    ProgressPercent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    PredecessorTaskId = table.Column<Guid>(type: "uuid", nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedule_tasks", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_schedule_tasks_BudgetVersionId_TaskCode",
                table: "schedule_tasks",
                columns: new[] { "BudgetVersionId", "TaskCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_schedule_tasks_ProjectId_BudgetVersionId",
                table: "schedule_tasks",
                columns: new[] { "ProjectId", "BudgetVersionId" });

            migrationBuilder.CreateIndex(
                name: "IX_schedule_tasks_TenantId",
                table: "schedule_tasks",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "schedule_tasks");
        }
    }
}

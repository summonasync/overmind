using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Overmind.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PlanningEpics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EpicId",
                table: "PlanningFeatures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PlanningEpics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2440, nullable: true),
                    Archived = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanningEpics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlanningEpics_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlanningFeatures_EpicId",
                table: "PlanningFeatures",
                column: "EpicId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanningEpics_ProjectId",
                table: "PlanningEpics",
                column: "ProjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_PlanningFeatures_PlanningEpics_EpicId",
                table: "PlanningFeatures",
                column: "EpicId",
                principalTable: "PlanningEpics",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PlanningFeatures_PlanningEpics_EpicId",
                table: "PlanningFeatures");

            migrationBuilder.DropTable(
                name: "PlanningEpics");

            migrationBuilder.DropIndex(
                name: "IX_PlanningFeatures_EpicId",
                table: "PlanningFeatures");

            migrationBuilder.DropColumn(
                name: "EpicId",
                table: "PlanningFeatures");
        }
    }
}

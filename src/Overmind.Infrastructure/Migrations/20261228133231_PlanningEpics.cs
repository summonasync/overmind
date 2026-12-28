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
                name: "IX_PlanningEpics_ProjectId",
                table: "PlanningEpics",
                column: "ProjectId");

            // Raw SQL on purpose: SQLite can only add a foreign key through a temp-copy rebuild, and
            // EF Core defers that rebuild until after every other operation of the migration, so any
            // attempt to recreate the planning FTS triggers in this migration would run before the
            // rebuild drops them again. Hand-rolling the rebuild keeps the order explicit: the copy
            // preserves rowids (feature_fts keeps its rowid mapping), then indexes and the triggers
            // from AddPlanningFts are recreated on the renamed table.
            migrationBuilder.Sql(
                """
                CREATE TABLE "ef_temp_PlanningFeatures" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_PlanningFeatures" PRIMARY KEY,
                    "Body" TEXT NOT NULL,
                    "ClaimSessionId" TEXT NULL,
                    "ClaimedAt" TEXT NULL,
                    "ClaimedByAlias" TEXT NULL,
                    "ClaimedByHuman" INTEGER NOT NULL DEFAULT 0,
                    "ClaimedByVendor" TEXT NULL,
                    "CodeSurfaces" TEXT NULL,
                    "CreatedAt" TEXT NOT NULL,
                    "EpicId" TEXT NULL,
                    "EstimateBucket" TEXT NULL,
                    "EstimateHours" REAL NULL,
                    "EstimateSize" TEXT NULL,
                    "EstimatedAt" TEXT NULL,
                    "EstimatedBy" TEXT NULL,
                    "Lane" TEXT NULL,
                    "PinnedBranch" TEXT NULL,
                    "PinnedWorktreePath" TEXT NULL,
                    "Priority" INTEGER NOT NULL DEFAULT 2,
                    "ProjectId" TEXT NOT NULL,
                    "QueuePosition" INTEGER NOT NULL DEFAULT 0,
                    "Slug" TEXT NOT NULL,
                    "Status" INTEGER NOT NULL,
                    "Title" TEXT NOT NULL,
                    "UpdatedAt" TEXT NOT NULL,
                    "Version" INTEGER NOT NULL,
                    CONSTRAINT "FK_PlanningFeatures_PlanningEpics_EpicId" FOREIGN KEY ("EpicId") REFERENCES "PlanningEpics" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_PlanningFeatures_Projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES "Projects" ("Id") ON DELETE CASCADE
                );

                INSERT INTO "ef_temp_PlanningFeatures" (rowid, "Id", "Body", "ClaimSessionId", "ClaimedAt", "ClaimedByAlias", "ClaimedByHuman", "ClaimedByVendor", "CodeSurfaces", "CreatedAt", "EpicId", "EstimateBucket", "EstimateHours", "EstimateSize", "EstimatedAt", "EstimatedBy", "Lane", "PinnedBranch", "PinnedWorktreePath", "Priority", "ProjectId", "QueuePosition", "Slug", "Status", "Title", "UpdatedAt", "Version")
                SELECT rowid, "Id", "Body", "ClaimSessionId", "ClaimedAt", "ClaimedByAlias", "ClaimedByHuman", "ClaimedByVendor", "CodeSurfaces", "CreatedAt", "EpicId", "EstimateBucket", "EstimateHours", "EstimateSize", "EstimatedAt", "EstimatedBy", "Lane", "PinnedBranch", "PinnedWorktreePath", "Priority", "ProjectId", "QueuePosition", "Slug", "Status", "Title", "UpdatedAt", "Version"
                FROM "PlanningFeatures";
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = 0;", suppressTransaction: true);

            migrationBuilder.Sql(
                """
                DROP TABLE "PlanningFeatures";
                ALTER TABLE "ef_temp_PlanningFeatures" RENAME TO "PlanningFeatures";
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = 1;", suppressTransaction: true);

            migrationBuilder.Sql(
                """
                CREATE UNIQUE INDEX "IX_PlanningFeatures_ProjectId_Slug" ON "PlanningFeatures" ("ProjectId", "Slug");
                CREATE INDEX "IX_PlanningFeatures_EpicId" ON "PlanningFeatures" ("EpicId");

                CREATE TRIGGER trg_feature_fts_insert AFTER INSERT ON PlanningFeatures BEGIN
                    INSERT INTO feature_fts(rowid, title, body) VALUES (NEW.rowid, NEW.Title, NEW.Body);
                END;

                CREATE TRIGGER trg_feature_fts_update AFTER UPDATE ON PlanningFeatures BEGIN
                    UPDATE feature_fts SET title = NEW.Title, body = NEW.Body WHERE rowid = OLD.rowid;
                END;

                CREATE TRIGGER trg_feature_fts_delete AFTER DELETE ON PlanningFeatures BEGIN
                    DELETE FROM feature_fts WHERE rowid = OLD.rowid;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("PRAGMA foreign_keys = 0;", suppressTransaction: true);

            migrationBuilder.Sql(
                """
                CREATE TABLE "ef_temp_PlanningFeatures" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_PlanningFeatures" PRIMARY KEY,
                    "Body" TEXT NOT NULL,
                    "ClaimSessionId" TEXT NULL,
                    "ClaimedAt" TEXT NULL,
                    "ClaimedByAlias" TEXT NULL,
                    "ClaimedByHuman" INTEGER NOT NULL DEFAULT 0,
                    "ClaimedByVendor" TEXT NULL,
                    "CodeSurfaces" TEXT NULL,
                    "CreatedAt" TEXT NOT NULL,
                    "EstimateBucket" TEXT NULL,
                    "EstimateHours" REAL NULL,
                    "EstimateSize" TEXT NULL,
                    "EstimatedAt" TEXT NULL,
                    "EstimatedBy" TEXT NULL,
                    "Lane" TEXT NULL,
                    "PinnedBranch" TEXT NULL,
                    "PinnedWorktreePath" TEXT NULL,
                    "Priority" INTEGER NOT NULL DEFAULT 2,
                    "ProjectId" TEXT NOT NULL,
                    "QueuePosition" INTEGER NOT NULL DEFAULT 0,
                    "Slug" TEXT NOT NULL,
                    "Status" INTEGER NOT NULL,
                    "Title" TEXT NOT NULL,
                    "UpdatedAt" TEXT NOT NULL,
                    "Version" INTEGER NOT NULL,
                    CONSTRAINT "FK_PlanningFeatures_Projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES "Projects" ("Id") ON DELETE CASCADE
                );

                INSERT INTO "ef_temp_PlanningFeatures" (rowid, "Id", "Body", "ClaimSessionId", "ClaimedAt", "ClaimedByAlias", "ClaimedByHuman", "ClaimedByVendor", "CodeSurfaces", "CreatedAt", "EstimateBucket", "EstimateHours", "EstimateSize", "EstimatedAt", "EstimatedBy", "Lane", "PinnedBranch", "PinnedWorktreePath", "Priority", "ProjectId", "QueuePosition", "Slug", "Status", "Title", "UpdatedAt", "Version")
                SELECT rowid, "Id", "Body", "ClaimSessionId", "ClaimedAt", "ClaimedByAlias", "ClaimedByHuman", "ClaimedByVendor", "CodeSurfaces", "CreatedAt", "EstimateBucket", "EstimateHours", "EstimateSize", "EstimatedAt", "EstimatedBy", "Lane", "PinnedBranch", "PinnedWorktreePath", "Priority", "ProjectId", "QueuePosition", "Slug", "Status", "Title", "UpdatedAt", "Version"
                FROM "PlanningFeatures";

                DROP TABLE "PlanningFeatures";
                ALTER TABLE "ef_temp_PlanningFeatures" RENAME TO "PlanningFeatures";
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = 1;", suppressTransaction: true);

            migrationBuilder.Sql(
                """
                CREATE UNIQUE INDEX "IX_PlanningFeatures_ProjectId_Slug" ON "PlanningFeatures" ("ProjectId", "Slug");

                CREATE TRIGGER trg_feature_fts_insert AFTER INSERT ON PlanningFeatures BEGIN
                    INSERT INTO feature_fts(rowid, title, body) VALUES (NEW.rowid, NEW.Title, NEW.Body);
                END;

                CREATE TRIGGER trg_feature_fts_update AFTER UPDATE ON PlanningFeatures BEGIN
                    UPDATE feature_fts SET title = NEW.Title, body = NEW.Body WHERE rowid = OLD.rowid;
                END;

                CREATE TRIGGER trg_feature_fts_delete AFTER DELETE ON PlanningFeatures BEGIN
                    DELETE FROM feature_fts WHERE rowid = OLD.rowid;
                END;
                """);

            migrationBuilder.DropTable(
                name: "PlanningEpics");
        }
    }
}

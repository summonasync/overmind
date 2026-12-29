using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Overmind.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PlanningEpicOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EpicOrder",
                table: "PlanningFeatures",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Raw SQL on purpose: EF renders DropColumn as a temp-copy rebuild that runs after every
            // other operation of the migration, dropping the planning FTS triggers and assigning fresh
            // rowids behind feature_fts' rowid mapping. Hand-rolling the rebuild keeps the order
            // explicit: the copy preserves rowids, then the epic index, the unique slug index and the
            // three triggers from AddPlanningFts are recreated on the renamed table.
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

                DROP TABLE "PlanningFeatures";
                ALTER TABLE "ef_temp_PlanningFeatures" RENAME TO "PlanningFeatures";
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = 1;", suppressTransaction: true);

            migrationBuilder.Sql(
                """
                CREATE INDEX "IX_PlanningFeatures_EpicId" ON "PlanningFeatures" ("EpicId");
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
        }
    }
}

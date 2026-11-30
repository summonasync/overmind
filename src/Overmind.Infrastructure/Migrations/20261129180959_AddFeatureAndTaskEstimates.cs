using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Overmind.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFeatureAndTaskEstimates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EstimateBucket",
                table: "PlanningFeatures",
                type: "TEXT",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EstimateHours",
                table: "PlanningFeatures",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EstimateSize",
                table: "PlanningFeatures",
                type: "TEXT",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EstimatedAt",
                table: "PlanningFeatures",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EstimatedBy",
                table: "PlanningFeatures",
                type: "TEXT",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EstimateBucket",
                table: "PlanningArtifacts",
                type: "TEXT",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "EstimateHours",
                table: "PlanningArtifacts",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EstimateSize",
                table: "PlanningArtifacts",
                type: "TEXT",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EstimatedAt",
                table: "PlanningArtifacts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EstimatedBy",
                table: "PlanningArtifacts",
                type: "TEXT",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Raw SQL on purpose: the generated DropColumn rebuilds the table through a temp
            // copy, which silently drops the planning FTS triggers living on both tables.
            foreach (var column in new[]
                     {
                         "EstimateHours", "EstimateSize", "EstimateBucket", "EstimatedAt", "EstimatedBy"
                     })
            {
                migrationBuilder.Sql($"""ALTER TABLE "PlanningFeatures" DROP COLUMN "{column}";""");
                migrationBuilder.Sql($"""ALTER TABLE "PlanningArtifacts" DROP COLUMN "{column}";""");
            }
        }
    }
}

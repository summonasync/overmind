using Microsoft.EntityFrameworkCore;
using Overmind.Core;
using Overmind.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Overmind.Infrastructure.Tests;

public sealed class FeatureTaskEstimateMigrationTests : IDisposable
{
    private const string PreEstimatesHead = "20261128154823_NormalizeClaimSpanIdCasing";

    private const string PlanningFtsTriggersInSchema =
        """
        SELECT COUNT(*) FROM sqlite_master
        WHERE type = 'trigger' AND name IN (
            'trg_feature_fts_insert', 'trg_feature_fts_update', 'trg_feature_fts_delete',
            'trg_artifact_fts_insert', 'trg_artifact_fts_update', 'trg_artifact_fts_delete')
        """;

    private readonly string _path =
        Path.Combine(Path.GetTempPath(), $"overmind-estimates-{Guid.NewGuid():N}.db");

    [Fact]
    public void Migrate_LegacyRows_ReadAsNoEstimate_NotAsZeroHours()
    {
        using (var db = CreateContext())
        {
            db.Database.Migrate(PreEstimatesHead);
            SeedLegacyShape(db);

            db.Database.Migrate();
        }

        using (var db = CreateContext())
        {
            db.PlanningFeatures.Count(f => f.EstimateHours != null).ShouldBe(0);
            db.PlanningFeatures.Count(f => f.EstimateSize != null).ShouldBe(0);
            db.PlanningFeatures.Count(f => f.EstimatedAt != null).ShouldBe(0);
            db.PlanningArtifacts.Count(a => a.EstimateHours != null).ShouldBe(0);
            db.PlanningArtifacts.Count(a => a.EstimatedBy != null).ShouldBe(0);

            var feature = db.PlanningFeatures.Single(f => f.Slug == "002-legacy");
            feature.EstimateHours.ShouldBeNull();
            feature.EstimateSize.ShouldBeNull();
            feature.EstimateBucket.ShouldBeNull();
            feature.EstimatedAt.ShouldBeNull();
            feature.EstimatedBy.ShouldBeNull();

            var task = db.PlanningArtifacts.Single(a => a.Kind == PlanningArtifactKind.Task);
            task.EstimateHours.ShouldBeNull();
            task.EstimateSize.ShouldBeNull();
            task.EstimatedAt.ShouldBeNull();
        }
    }

    [Fact]
    public void Migrate_EstimatedRows_RoundTripThroughRealAndTextColumns()
    {
        var taskBody = "<goal>Wire the columns.</goal>\n";
        DateTime? stampedAt = null;
        var windowStart = DateTime.UtcNow;
        DateTime windowEnd;

        using (var db = CreateContext())
        {
            db.Database.Migrate();

            var project = Project.Create("estimates", "/tmp/estimates");
            db.Projects.Add(project);

            var feature = PlanningFeature.Create(project.Id, "001-estimates", "Estimates", "<goal>Ship it.</goal>\n");
            feature.SetEstimate(8.5, "m", "UI-Std", "Rex (claude)", PlanningLogSource.Agent);
            db.PlanningFeatures.Add(feature);

            var task = PlanningArtifact.Create(feature.Id, PlanningArtifactKind.Task, taskBody, order: 1);
            task.SetEstimate(4, null, "qa-manual", "human (ui)");
            db.PlanningArtifacts.Add(task);

            db.SaveChanges();
            stampedAt = feature.EstimatedAt;
            windowEnd = DateTime.UtcNow;
        }

        using (var db = CreateContext())
        {
            var feature = db.PlanningFeatures.Single();
            feature.EstimateHours.ShouldBe(8.5);
            feature.EstimateSize.ShouldBe("M");
            feature.EstimateBucket.ShouldBe("ui-std");
            feature.EstimatedBy.ShouldBe("Rex (claude)");

            // SQLite keeps instants as TEXT and reads them back Unspecified; the write window is
            // what proves the stored value is the same UTC instant the entity stamped.
            feature.EstimatedAt.ShouldBe(stampedAt);
            feature.EstimatedAt!.Value.ShouldBeGreaterThanOrEqualTo(windowStart);
            feature.EstimatedAt!.Value.ShouldBeLessThanOrEqualTo(windowEnd);

            var stored = db.PlanningArtifacts.Single();
            stored.EstimateHours.ShouldBe(4.0);
            stored.EstimateSize.ShouldBeNull();
            stored.EstimateBucket.ShouldBe("qa-manual");
            stored.Body.ShouldBe(taskBody);
        }
    }

    [Fact]
    public async Task Migrate_DownToPreEstimatesHead_DropsColumnsAndKeepsFtsTriggers()
    {
        using (var db = CreateContext())
        {
            db.Database.Migrate();
        }

        using (var db = CreateContext())
        {
            db.Database.Migrate(PreEstimatesHead);

            ColumnNames(db, "PlanningFeatures").ShouldNotContain("EstimateHours");
            ColumnNames(db, "PlanningArtifacts").ShouldNotContain("EstimatedBy");
            (await PlanningFtsProbe.CountAsync(db, PlanningFtsTriggersInSchema)).ShouldBe(6);
        }
    }

    [Fact]
    public void Migrate_UpDownUp_AddsTheColumnsOnce()
    {
        using (var db = CreateContext())
        {
            db.Database.Migrate();
            db.Database.Migrate(PreEstimatesHead);
            db.Database.Migrate();

            ColumnNames(db, "PlanningFeatures").Count(n => n == "EstimateHours").ShouldBe(1);
            ColumnNames(db, "PlanningArtifacts").Count(n => n == "EstimateBucket").ShouldBe(1);
        }
    }

    private static void SeedLegacyShape(OvermindDbContext db)
    {
        var now = DateTime.UtcNow;
        var projectId = Guid.NewGuid();
        var featureId = Guid.NewGuid();
        var taskKind = (int)PlanningArtifactKind.Task;
        var specKind = (int)PlanningArtifactKind.Spec;
        var draft = (int)PlanningArtifactStatus.Draft;
        var todo = (int)PlanningArtifactStatus.Todo;
        var light = (int)PlanningReviewLevel.Light;

        db.Database.ExecuteSql(
            $"INSERT INTO Projects (Id, Name, DiskPath, Description, CreatedAt) VALUES ({projectId}, 'legacy-estimates', '/tmp/legacy-estimates', '', {now})");

        db.Database.ExecuteSql(
            $"""
             INSERT INTO PlanningFeatures (Id, ProjectId, Slug, Title, Body, Status, Priority, QueuePosition, ClaimedByHuman, Version, CreatedAt, UpdatedAt)
             VALUES ({featureId}, {projectId}, '002-legacy', 'Legacy', 'written before estimates existed', 0, 2, 1, 0, 1, {now}, {now})
             """);

        db.Database.ExecuteSql(
            $"""
             INSERT INTO PlanningArtifacts (Id, FeatureId, Kind, Status, Review, Body, "Order", ContentUpdatedAt, Independent, Version, CreatedAt, UpdatedAt)
             VALUES
                 ({Guid.NewGuid()}, {featureId}, {specKind}, {draft}, {light}, 'legacy spec', 0, {now}, 0, 1, {now}, {now}),
                 ({Guid.NewGuid()}, {featureId}, {taskKind}, {todo}, {light}, 'legacy task', 1, {now}, 0, 1, {now}, {now})
             """);
    }

    private static List<string> ColumnNames(OvermindDbContext db, string table) =>
        [.. db.Database
            .SqlQuery<string>($"SELECT name FROM pragma_table_info({table})")
            .AsEnumerable()];

    private OvermindDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<OvermindDbContext>()
            .UseSqlite($"Data Source={_path};Pooling=false")
            .Options;

        return new OvermindDbContext(options);
    }

    public void Dispose()
    {
        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            var file = _path + suffix;
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Overmind.Core;
using Overmind.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Overmind.Infrastructure.Tests;

public sealed class PlanningEpicsMigrationTests : IDisposable
{
    private const string PreEpicsHead = "20261129203025_AddProjectEstimateDisplay";

    private const string FeatureTriggersInSchema =
        """
        SELECT COUNT(*) FROM sqlite_master
        WHERE type = 'trigger' AND name IN (
            'trg_feature_fts_insert', 'trg_feature_fts_update', 'trg_feature_fts_delete')
        """;

    private const string EpicObjectsInSchema =
        """
        SELECT (SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'PlanningEpics') +
               (SELECT COUNT(*) FROM pragma_table_info('PlanningFeatures') WHERE name = 'EpicId')
        """;

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"overmind-planning-epics-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task Migrate_Fresh_CreatesEpicTableColumnAndRearmsFeatureTriggers()
    {
        using var db = CreateContext();
        db.Database.Migrate();

        (await PlanningFtsProbe.CountAsync(db, EpicObjectsInSchema)).ShouldBe(2);
        (await PlanningFtsProbe.CountAsync(db, FeatureTriggersInSchema)).ShouldBe(3);
    }

    [Fact]
    public async Task Migrate_UpFromLegacy_PreservesRowsRowidsAndFtsIndex()
    {
        using (var db = CreateContext())
        {
            db.Database.Migrate(PreEpicsHead);
            SeedLegacyFeatures(db);
            db.Database.Migrate();
        }

        using var verify = CreateContext();
        (await verify.PlanningFeatures.CountAsync()).ShouldBe(2);

        (await PlanningFtsProbe.CountAsync(
            verify, "SELECT COUNT(*) FROM feature_fts WHERE feature_fts MATCH $term", "epicsdemo")).ShouldBe(2);
        (await PlanningFtsProbe.CountAsync(
            verify, "SELECT COUNT(*) FROM feature_fts JOIN PlanningFeatures f ON f.rowid = feature_fts.rowid")).ShouldBe(2);
        (await PlanningFtsProbe.CountAsync(verify, FeatureTriggersInSchema)).ShouldBe(3);

        var project = await verify.Projects.SingleAsync();
        verify.PlanningEpics.Add(PlanningEpic.Create(project.Id, "Platform", null));
        await verify.SaveChangesAsync();
        var epic = await verify.PlanningEpics.SingleAsync();
        var feature = await verify.PlanningFeatures.SingleAsync(f => f.Slug == "legacy-epics-one");
        feature.SetEpic(epic.Id);
        feature.Update(null, "rearmed quokka body");
        await verify.SaveChangesAsync();

        (await PlanningFtsProbe.CountAsync(
            verify, "SELECT COUNT(*) FROM feature_fts WHERE feature_fts MATCH $term", "quokka")).ShouldBe(1);
        (await PlanningFtsProbe.CountAsync(
            verify, "SELECT COUNT(*) FROM feature_fts WHERE feature_fts MATCH $term", "beta")).ShouldBe(1);
    }

    [Fact]
    public async Task Migrate_DownThenUp_RoundTripsFeaturesAndRearmsTriggers()
    {
        using (var db = CreateContext())
        {
            db.Database.Migrate();
            var project = Project.Create("epics-roundtrip", "/tmp/epics-roundtrip", string.Empty);
            db.Projects.Add(project);
            db.PlanningEpics.Add(PlanningEpic.Create(project.Id, "Platform", "shared foundation"));
            db.PlanningFeatures.Add(
                PlanningFeature.Create(project.Id, "roundtrip", "Epicsdemo roundtrip", "epicsdemo roundtrip body"));
            await db.SaveChangesAsync();

            var epic = await db.PlanningEpics.SingleAsync();
            var feature = await db.PlanningFeatures.SingleAsync(f => f.Slug == "roundtrip");
            feature.SetEpic(epic.Id);
            await db.SaveChangesAsync();
        }

        using (var db = CreateContext())
        {
            db.Database.Migrate(PreEpicsHead);

            (await PlanningFtsProbe.CountAsync(db, EpicObjectsInSchema)).ShouldBe(0);
            (await PlanningFtsProbe.CountAsync(db, FeatureTriggersInSchema)).ShouldBe(3);
            (await PlanningFtsProbe.CountAsync(
                db, "SELECT COUNT(*) FROM PlanningFeatures WHERE Slug = 'roundtrip'")).ShouldBe(1);
            (await PlanningFtsProbe.CountAsync(
                db, "SELECT COUNT(*) FROM feature_fts WHERE feature_fts MATCH $term", "epicsdemo")).ShouldBe(1);
        }

        using (var db = CreateContext())
        {
            db.Database.Migrate();

            (await PlanningFtsProbe.CountAsync(db, EpicObjectsInSchema)).ShouldBe(2);
            var project = await db.Projects.SingleAsync();
            db.PlanningEpics.Add(PlanningEpic.Create(project.Id, "Mobile", null));
            await db.SaveChangesAsync();
            var epic = await db.PlanningEpics.SingleAsync();
            var feature = await db.PlanningFeatures.SingleAsync(f => f.Slug == "roundtrip");
            feature.EpicId.ShouldBeNull();
            feature.SetEpic(epic.Id);
            feature.Update(null, "rearmed narwhal body");
            await db.SaveChangesAsync();

            feature.EpicId.ShouldBe(epic.Id);
            (await PlanningFtsProbe.CountAsync(
                db, "SELECT COUNT(*) FROM feature_fts WHERE feature_fts MATCH $term", "narwhal")).ShouldBe(1);
        }
    }

    private static void SeedLegacyFeatures(OvermindDbContext db)
    {
        var now = DateTime.UtcNow;
        var projectId = Guid.NewGuid();
        var featureOne = Guid.NewGuid();
        var featureTwo = Guid.NewGuid();

        db.Database.ExecuteSql(
            $"INSERT INTO Projects (Id, Name, DiskPath, Description, CreatedAt) VALUES ({projectId}, 'legacy-epics', '/tmp/legacy-epics', '', {now})");

        db.Database.ExecuteSql(
            $"""
             INSERT INTO PlanningFeatures (rowid, Id, ProjectId, Slug, Title, Body, Status, Version, CreatedAt, UpdatedAt)
             VALUES
                 (31, {featureOne}, {projectId}, 'legacy-epics-one', 'Epicsdemo legacy alpha', 'epicsdemo alpha', 0, 1, {now}, {now}),
                 (32, {featureTwo}, {projectId}, 'legacy-epics-two', 'Epicsdemo legacy beta', 'epicsdemo beta', 0, 1, {now}, {now})
             """);
    }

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

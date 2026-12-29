using Microsoft.EntityFrameworkCore;
using Overmind.Core;
using Overmind.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Overmind.Infrastructure.Tests;

public sealed class PlanningEpicOrderMigrationTests : IDisposable
{
    private const string PreEpicOrderHead = "20261228133231_PlanningEpics";

    private const string EpicOrderColumnInSchema =
        """
        SELECT COUNT(*) FROM pragma_table_info('PlanningFeatures') WHERE name = 'EpicOrder'
        """;

    private const string FeatureTriggersInSchema =
        """
        SELECT COUNT(*) FROM sqlite_master
        WHERE type = 'trigger' AND name IN (
            'trg_feature_fts_insert', 'trg_feature_fts_update', 'trg_feature_fts_delete')
        """;

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"overmind-planning-epic-order-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task Migrate_Fresh_AddsEpicOrderColumnAndKeepsTriggersArmed()
    {
        using var db = CreateContext();
        db.Database.Migrate();

        (await PlanningFtsProbe.CountAsync(db, EpicOrderColumnInSchema)).ShouldBe(1);
        (await PlanningFtsProbe.CountAsync(db, FeatureTriggersInSchema)).ShouldBe(3);
    }

    [Fact]
    public async Task Migrate_UpFromLegacy_PreservesRowsRowidsTriggersAndNullOrder()
    {
        using (var db = CreateContext())
        {
            db.Database.Migrate(PreEpicOrderHead);
            SeedLegacyFeatures(db);
            db.Database.Migrate();
        }

        using var verify = CreateContext();
        (await PlanningFtsProbe.CountAsync(verify, EpicOrderColumnInSchema)).ShouldBe(1);
        (await PlanningFtsProbe.CountAsync(verify, FeatureTriggersInSchema)).ShouldBe(3);
        (await PlanningFtsProbe.CountAsync(
            verify, "SELECT COUNT(*) FROM PlanningFeatures WHERE EpicOrder IS NOT NULL")).ShouldBe(0);

        var features = await verify.PlanningFeatures.OrderBy(f => f.Slug).ToListAsync();
        features.Count.ShouldBe(2);
        features.ShouldAllBe(f => f.EpicOrder == null);

        (await PlanningFtsProbe.CountAsync(
            verify, "SELECT COUNT(*) FROM feature_fts WHERE feature_fts MATCH $term", "orderdemo")).ShouldBe(2);
        (await PlanningFtsProbe.CountAsync(
            verify, "SELECT COUNT(*) FROM feature_fts JOIN PlanningFeatures f ON f.rowid = feature_fts.rowid")).ShouldBe(2);

        verify.Database.ExecuteSql(
            $"UPDATE PlanningFeatures SET EpicOrder = 3 WHERE Slug = 'legacy-order-one'");

        var ordered = await verify.PlanningFeatures.AsNoTracking().SingleAsync(f => f.Slug == "legacy-order-one");
        ordered.EpicOrder.ShouldBe(3);
        (await verify.PlanningFeatures.AsNoTracking().SingleAsync(f => f.Slug == "legacy-order-two"))
            .EpicOrder.ShouldBeNull();
    }

    [Fact]
    public async Task Migrate_DownThenUp_RoundTripsFeaturesRearmsTriggersAndDropsOrder()
    {
        using (var db = CreateContext())
        {
            db.Database.Migrate();
            var project = Project.Create("epic-order-roundtrip", "/tmp/epic-order-roundtrip", string.Empty);
            db.Projects.Add(project);
            db.PlanningFeatures.Add(
                PlanningFeature.Create(project.Id, "roundtrip", "Orderdemo roundtrip", "orderdemo roundtrip body"));
            await db.SaveChangesAsync();

            db.Database.ExecuteSql(
                $"UPDATE PlanningFeatures SET EpicOrder = 2 WHERE Slug = 'roundtrip'");
        }

        using (var db = CreateContext())
        {
            db.Database.Migrate(PreEpicOrderHead);

            (await PlanningFtsProbe.CountAsync(db, EpicOrderColumnInSchema)).ShouldBe(0);
            (await PlanningFtsProbe.CountAsync(db, FeatureTriggersInSchema)).ShouldBe(3);
            (await PlanningFtsProbe.CountAsync(
                db, "SELECT COUNT(*) FROM PlanningFeatures WHERE Slug = 'roundtrip'")).ShouldBe(1);
            (await PlanningFtsProbe.CountAsync(
                db, "SELECT COUNT(*) FROM feature_fts WHERE feature_fts MATCH $term", "orderdemo")).ShouldBe(1);
            (await PlanningFtsProbe.CountAsync(
                db, "SELECT COUNT(*) FROM feature_fts JOIN PlanningFeatures f ON f.rowid = feature_fts.rowid")).ShouldBe(1);
        }

        using (var db = CreateContext())
        {
            db.Database.Migrate();

            (await PlanningFtsProbe.CountAsync(db, EpicOrderColumnInSchema)).ShouldBe(1);
            (await PlanningFtsProbe.CountAsync(db, FeatureTriggersInSchema)).ShouldBe(3);

            var feature = await db.PlanningFeatures.SingleAsync(f => f.Slug == "roundtrip");
            feature.EpicOrder.ShouldBeNull();

            feature.Update(null, "rearmed capybara body");
            await db.SaveChangesAsync();
            (await PlanningFtsProbe.CountAsync(
                db, "SELECT COUNT(*) FROM feature_fts WHERE feature_fts MATCH $term", "capybara")).ShouldBe(1);
            (await PlanningFtsProbe.CountAsync(
                db, "SELECT COUNT(*) FROM feature_fts WHERE feature_fts MATCH $term", "roundtrip")).ShouldBe(1);
        }
    }

    private static void SeedLegacyFeatures(OvermindDbContext db)
    {
        var now = DateTime.UtcNow;
        var projectId = Guid.NewGuid();
        var featureOne = Guid.NewGuid();
        var featureTwo = Guid.NewGuid();

        db.Database.ExecuteSql(
            $"INSERT INTO Projects (Id, Name, DiskPath, Description, CreatedAt) VALUES ({projectId}, 'legacy-order', '/tmp/legacy-order', '', {now})");

        db.Database.ExecuteSql(
            $"""
             INSERT INTO PlanningFeatures (rowid, Id, ProjectId, Slug, Title, Body, Status, Version, CreatedAt, UpdatedAt)
             VALUES
                 (41, {featureOne}, {projectId}, 'legacy-order-one', 'Orderdemo legacy alpha', 'orderdemo alpha', 0, 1, {now}, {now}),
                 (42, {featureTwo}, {projectId}, 'legacy-order-two', 'Orderdemo legacy beta', 'orderdemo beta', 0, 1, {now}, {now})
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

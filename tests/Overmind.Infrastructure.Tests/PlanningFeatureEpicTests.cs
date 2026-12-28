using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Overmind.Core;
using Overmind.Infrastructure.Configuration;
using Overmind.Infrastructure.Persistence;
using Overmind.Infrastructure.Planning;
using Shouldly;
using Xunit;

namespace Overmind.Infrastructure.Tests;

public sealed class PlanningFeatureEpicTests : IDisposable, IAsyncLifetime
{
    private readonly TempDatabase _db = new();
    private readonly OvermindDbContext _context;
    private readonly IPlanningMaterializer _materializer;
    private readonly Guid _projectId;

    public PlanningFeatureEpicTests()
    {
        _context = _db.CreateContext();
        _materializer = Substitute.For<IPlanningMaterializer>();
        _materializer.SyncAsync(Arg.Any<Guid>(), Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new PlanningMaterializationReport(
                Guid.Empty, PlanningMaterialization.Off, [], [], []));
        _materializer.ClearAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new PlanningMaterializationReport(
                Guid.Empty, PlanningMaterialization.Off, [], [], []));

        var project = Project.Create($"test-{Guid.NewGuid():N}", Path.GetTempPath(), string.Empty);
        _context.Projects.Add(project);
        _context.SaveChanges();
        _projectId = project.Id;
    }

    public async Task InitializeAsync() =>
        await TestPlanningDispatcher.EnableSyncModeAsync(_context);

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _context.Dispose();
        _db.Dispose();
    }

    [Fact]
    public async Task Update_EpicId_AssignsMembership()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBe(epic.Id);
        stored.Body.ShouldContain($"epic set: '{epic.Name}'");
    }

    [Fact]
    public async Task Update_Reassign_ReplacesPreviousEpic()
    {
        var service = CreateFeatureService();
        var first = await CreateEpicAsync("Platform");
        var second = await CreateEpicAsync("Mobile");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(first.Id), ct: default);

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(second.Id), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBe(second.Id);
        stored.EpicId.ShouldNotBe(first.Id);
        stored.Body.ShouldContain($"epic set: '{second.Name}'");
    }

    [Fact]
    public async Task Update_ExplicitNullEpic_ClearsMembershipWithoutTouchingOtherFields()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, codeSurfaces: ["src/web/**"], epic: new EpicWrite(epic.Id), ct: default);

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(null), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBeNull();
        stored.Title.ShouldBe("Title");
        stored.Lane.ShouldBeNull();
        CodeSurfacesJson.Deserialize(stored.CodeSurfaces).ShouldBe(["src/web/**"]);
        stored.Body.ShouldContain("epic cleared");
    }

    [Fact]
    public async Task Update_AbsentEpicWrite_LeavesMembershipUntouched()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), ct: default);
        var before = await StoredFeatureAsync("feat");

        await service.UpdateAsync(_projectId, "feat", "Renamed", null, null, ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBe(epic.Id);
        stored.Title.ShouldBe("Renamed");
    }

    [Fact]
    public async Task Update_SameEpic_NoSecondLogLine()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), ct: default);
        var afterFirstSet = (await StoredFeatureAsync("feat")).Body;

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.Body.ShouldBe(afterFirstSet);
    }

    [Fact]
    public async Task Update_EpicFromOtherProject_Refused()
    {
        var service = CreateFeatureService();
        var otherProject = Project.Create($"test-{Guid.NewGuid():N}", Path.GetTempPath(), string.Empty);
        _context.Projects.Add(otherProject);
        _context.SaveChanges();
        var foreignEpic = PlanningEpic.Create(otherProject.Id, "Foreign", null);
        _context.PlanningEpics.Add(foreignEpic);
        _context.SaveChanges();
        await service.CreateAsync(_projectId, "feat", "Title", "body");

        var ex = await Should.ThrowAsync<PlanningException>(() =>
            service.UpdateAsync(_projectId, "feat", null, null, null,
                lane: null, epic: new EpicWrite(foreignEpic.Id), ct: default));

        ex.Code.ShouldBe(PlanningFailureCode.EpicProjectMismatch);
        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBeNull();
    }

    [Fact]
    public async Task Update_ArchivedEpic_Refused()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Retired");
        epic.Archive();
        _context.SaveChanges();
        await service.CreateAsync(_projectId, "feat", "Title", "body");

        var ex = await Should.ThrowAsync<PlanningException>(() =>
            service.UpdateAsync(_projectId, "feat", null, null, null,
                lane: null, epic: new EpicWrite(epic.Id), ct: default));

        ex.Code.ShouldBe(PlanningFailureCode.EpicArchived);
        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBeNull();
    }

    [Fact]
    public async Task Update_UnknownEpicId_Refused()
    {
        var service = CreateFeatureService();
        await service.CreateAsync(_projectId, "feat", "Title", "body");

        var ex = await Should.ThrowAsync<PlanningException>(() =>
            service.UpdateAsync(_projectId, "feat", null, null, null,
                lane: null, epic: new EpicWrite(Guid.NewGuid()), ct: default));

        ex.Code.ShouldBe(PlanningFailureCode.MissingEpic);
    }

    [Fact]
    public async Task Update_AgentDoorOverload_CarriesEpic()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");

        var updated = await service.UpdateAsync(
            _projectId, "feat", null, null, null, "joining platform",
            PlanningLogSource.Agent, lane: null, epic: new EpicWrite(epic.Id), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBe(epic.Id);
        stored.EpicId.ShouldBe(updated.EpicId);
        stored.Body.ShouldContain("joining platform");
        stored.Body.ShouldContain($"epic set: '{epic.Name}'");
    }

    private async Task<PlanningEpic> CreateEpicAsync(string name)
    {
        var epic = PlanningEpic.Create(_projectId, name, null);
        _context.PlanningEpics.Add(epic);
        await _context.SaveChangesAsync();
        return epic;
    }

    private async Task<PlanningFeature> StoredFeatureAsync(string slug) =>
        await _context.PlanningFeatures.AsNoTracking()
            .SingleAsync(f => f.ProjectId == _projectId && f.Slug == slug);

    private PlanningFeatureService CreateFeatureService() =>
        new(
            _context,
            _materializer,
            new BacklogImportSeeder(_context, new PlanningPolicy(_context, new AppSettingsService(_context))),
            new TaskDependencyService(_context, TestPlanningDispatcher.Create(_context, _materializer)),
            TestPlanningDispatcher.Create(_context, _materializer),
            NullLogger<PlanningFeatureService>.Instance);
}

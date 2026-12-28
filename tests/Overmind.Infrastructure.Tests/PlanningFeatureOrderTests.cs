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

public sealed class PlanningFeatureOrderTests : IDisposable, IAsyncLifetime
{
    private readonly TempDatabase _db = new();
    private readonly OvermindDbContext _context;
    private readonly IPlanningMaterializer _materializer;
    private readonly Guid _projectId;

    public PlanningFeatureOrderTests()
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
    public async Task Update_EpicOrderOnMember_SetsPosition()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), ct: default);

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, order: new OrderWrite(2), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicOrder.ShouldBe(2);
        stored.Body.ShouldContain("epic order set: 2");
    }

    [Fact]
    public async Task Update_AssignAndOrder_LandInOneWrite()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), order: new OrderWrite(3), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBe(epic.Id);
        stored.EpicOrder.ShouldBe(3);
        stored.Body.ShouldContain($"epic set: '{epic.Name}'");
        stored.Body.ShouldContain("epic order set: 3");
    }

    [Fact]
    public async Task Update_ReassignWithOrder_AppliesExplicitOrderOverTheReset()
    {
        var service = CreateFeatureService();
        var first = await CreateEpicAsync("Platform");
        var second = await CreateEpicAsync("Mobile");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(first.Id), order: new OrderWrite(2), ct: default);

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(second.Id), order: new OrderWrite(7), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBe(second.Id);
        stored.EpicOrder.ShouldBe(7);
        stored.Body.ShouldContain($"epic set: '{second.Name}'");
        stored.Body.ShouldContain("epic order set: 7");
    }

    [Fact]
    public async Task Update_ReassignWithoutOrder_ResetsOrderToFallback()
    {
        var service = CreateFeatureService();
        var first = await CreateEpicAsync("Platform");
        var second = await CreateEpicAsync("Mobile");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(first.Id), order: new OrderWrite(2), ct: default);

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(second.Id), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBe(second.Id);
        stored.EpicOrder.ShouldBeNull();
        stored.Body.ShouldNotContain("epic order cleared");
    }

    [Fact]
    public async Task Update_ClearEpic_ResetsOrder()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), order: new OrderWrite(4), ct: default);

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(null), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBeNull();
        stored.EpicOrder.ShouldBeNull();
        stored.Body.ShouldContain("epic cleared");
        stored.Body.ShouldNotContain("epic order cleared");
    }

    [Fact]
    public async Task Update_ExplicitNullOrder_ClearsToFallback()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), order: new OrderWrite(5), ct: default);

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, order: new OrderWrite(null), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBe(epic.Id);
        stored.EpicOrder.ShouldBeNull();
        stored.Body.ShouldContain("epic order cleared");
    }

    [Fact]
    public async Task Update_AbsentOrderWrite_LeavesOrderUntouched()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), order: new OrderWrite(5), ct: default);

        await service.UpdateAsync(_projectId, "feat", "Renamed", null, null, ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicOrder.ShouldBe(5);
        stored.Title.ShouldBe("Renamed");
    }

    [Fact]
    public async Task Update_SameOrder_NoChurn()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), order: new OrderWrite(2), ct: default);
        var afterSet = (await StoredFeatureAsync("feat")).Body;

        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, order: new OrderWrite(2), ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.Body.ShouldBe(afterSet);
    }

    [Fact]
    public async Task Update_OrderWithoutEpic_Refused()
    {
        var service = CreateFeatureService();
        await service.CreateAsync(_projectId, "feat", "Title", "body");

        var ex = await Should.ThrowAsync<PlanningException>(() =>
            service.UpdateAsync(_projectId, "feat", null, null, null,
                lane: null, order: new OrderWrite(1), ct: default));

        ex.Code.ShouldBe(PlanningFailureCode.EpicOrderWithoutEpic);
        var stored = await StoredFeatureAsync("feat");
        stored.EpicOrder.ShouldBeNull();
    }

    [Fact]
    public async Task Update_OrderWhileClearingEpic_RefusedBeforeMutation()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");
        await service.UpdateAsync(_projectId, "feat", null, null, null,
            lane: null, epic: new EpicWrite(epic.Id), order: new OrderWrite(2), ct: default);

        var ex = await Should.ThrowAsync<PlanningException>(() =>
            service.UpdateAsync(_projectId, "feat", null, null, null,
                lane: null, epic: new EpicWrite(null), order: new OrderWrite(3), ct: default));

        ex.Code.ShouldBe(PlanningFailureCode.EpicOrderWithoutEpic);
        var stored = await StoredFeatureAsync("feat");
        stored.EpicId.ShouldBe(epic.Id);
        stored.EpicOrder.ShouldBe(2);
    }

    [Fact]
    public async Task Update_AgentDoorOverload_CarriesOrder()
    {
        var service = CreateFeatureService();
        var epic = await CreateEpicAsync("Platform");
        await service.CreateAsync(_projectId, "feat", "Title", "body");

        var updated = await service.UpdateAsync(
            _projectId, "feat", null, null, null, "prioritize in platform",
            PlanningLogSource.Agent, lane: null, epic: new EpicWrite(epic.Id), order: new OrderWrite(1),
            ct: default);

        var stored = await StoredFeatureAsync("feat");
        stored.EpicOrder.ShouldBe(1);
        stored.EpicOrder.ShouldBe(updated.EpicOrder);
        stored.Body.ShouldContain("prioritize in platform");
        stored.Body.ShouldContain("epic order set: 1");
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

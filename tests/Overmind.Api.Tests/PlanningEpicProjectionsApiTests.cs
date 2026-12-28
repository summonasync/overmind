using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Overmind.Infrastructure.Planning;
using Overmind.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Overmind.Api.Tests;

public sealed class PlanningEpicProjectionsApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;
    private readonly string _sandboxDir;
    private readonly string _projectDir;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public PlanningEpicProjectionsApiTests()
    {
        _client = _factory.CreateClient();
        _sandboxDir = Path.Combine(Path.GetTempPath(), $"overmind-epic-proj-{Guid.NewGuid():N}");
        _projectDir = Path.Combine(_sandboxDir, "project");
        Directory.CreateDirectory(_projectDir);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();

        if (Directory.Exists(_sandboxDir))
        {
            Directory.Delete(_sandboxDir, recursive: true);
        }
    }

    [Fact]
    public async Task Board_AssignedRowsCarryEpicIdAndName_UnassignedRowsOmitBothKeys()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "Platform");
        await CreateFeatureAsync(project.Id, "in-epic", "In epic");
        await CreateFeatureAsync(project.Id, "free-row", "Free row");
        await AssignEpicAsync(project.Id, "in-epic", epic.Id);

        using var board = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/projects/{project.Id}/planning/features", JsonOptions);

        var rows = board!.RootElement.EnumerateArray().ToDictionary(r => r.GetProperty("slug").GetString()!);
        rows["in-epic"].GetProperty("epicId").GetGuid().ShouldBe(epic.Id);
        rows["in-epic"].GetProperty("epicName").GetString().ShouldBe("Platform");
        rows["free-row"].TryGetProperty("epicId", out _).ShouldBeFalse();
        rows["free-row"].TryGetProperty("epicName", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Queue_GroupsCarryLiveCountsMatchingFixtureStatuses()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "Platform");
        await CreateFeatureAsync(project.Id, "ep-draft", "Draft");
        await CreateFeatureAsync(project.Id, "ep-ready", "Ready");
        await CreateFeatureAsync(project.Id, "ep-active", "Active");
        await CreateFeatureAsync(project.Id, "ep-closed", "Closed");
        await CreateFeatureAsync(project.Id, "free-draft", "Free draft");
        foreach (var slug in new[] { "ep-draft", "ep-ready", "ep-active", "ep-closed" })
        {
            await AssignEpicAsync(project.Id, slug, epic.Id);
        }

        await SetStatusAsync(project.Id, "ep-ready", "ready");
        await SetStatusAsync(project.Id, "ep-active", "ready");
        await SetStatusAsync(project.Id, "ep-active", "inProgress");
        await BringToDoneAsync(project.Id, "ep-closed");

        using var queue = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/agent/projects/{project.Id}/planning/task-queue", JsonOptions);

        var groups = queue!.RootElement.GetProperty("groups").EnumerateArray().ToArray();
        groups.Length.ShouldBe(2);

        var platform = groups.Single(g => g.GetProperty("name").GetString() == "Platform");
        platform.GetProperty("epicId").GetGuid().ShouldBe(epic.Id);
        platform.GetProperty("archived").GetBoolean().ShouldBeFalse();
        var counts = platform.GetProperty("counts");
        counts.GetProperty("draft").GetInt32().ShouldBe(1);
        counts.GetProperty("ready").GetInt32().ShouldBe(1);
        counts.GetProperty("inProgress").GetInt32().ShouldBe(1);
        counts.GetProperty("review").GetInt32().ShouldBe(0);
        counts.GetProperty("done").GetInt32().ShouldBe(1);
        counts.GetProperty("awaitingHuman").GetInt32().ShouldBe(0);

        var unassigned = groups.Single(g => g.GetProperty("epicId").ValueKind == JsonValueKind.Null);
        unassigned.GetProperty("name").GetString().ShouldBe("unassigned");
        unassigned.GetProperty("counts").GetProperty("draft").GetInt32().ShouldBe(1);
        unassigned.GetProperty("counts").GetProperty("done").GetInt32().ShouldBe(0);

        var slugs = queue.RootElement.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("slug").GetString())
            .ToArray();
        slugs.ShouldNotContain("ep-closed");
        queue.RootElement.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("slug").GetString() == "ep-ready")
            .GetProperty("epicName").GetString().ShouldBe("Platform");
    }

    [Fact]
    public async Task Queue_AwaitingHumanPhaseCountsIntoGroupHeader()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "Platform");
        await CreateFeatureAsync(project.Id, "wait-tap", "Wait tap");
        await AssignEpicAsync(project.Id, "wait-tap", epic.Id);
        await SetStatusAsync(project.Id, "wait-tap", "ready");
        await SetStatusAsync(project.Id, "wait-tap", "inProgress");
        await SetStatusAsync(project.Id, "wait-tap", "review");
        await SeedValidatedArtifactAsync(project.Id, "wait-tap", "result");

        using var queue = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/agent/projects/{project.Id}/planning/task-queue", JsonOptions);

        var platform = queue!.RootElement.GetProperty("groups").EnumerateArray()
            .Single(g => g.GetProperty("name").GetString() == "Platform");
        platform.GetProperty("counts").GetProperty("review").GetInt32().ShouldBe(1);
        platform.GetProperty("counts").GetProperty("awaitingHuman").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task ZeroEpicProject_BoardAndQueueRenderWithoutAnyEpicKey()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "plain-a", "Plain A");
        await CreateFeatureAsync(project.Id, "plain-b", "Plain B");

        using var board = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/projects/{project.Id}/planning/features", JsonOptions);
        board!.RootElement.ValueKind.ShouldBe(JsonValueKind.Array);
        foreach (var row in board.RootElement.EnumerateArray())
        {
            row.TryGetProperty("epicId", out _).ShouldBeFalse();
            row.TryGetProperty("epicName", out _).ShouldBeFalse();
            row.GetProperty("slug").GetString().ShouldNotBeNull();
        }

        using var queue = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/agent/projects/{project.Id}/planning/task-queue", JsonOptions);
        queue!.RootElement.TryGetProperty("groups", out _).ShouldBeFalse();
        foreach (var row in queue.RootElement.GetProperty("items").EnumerateArray())
        {
            row.TryGetProperty("epicId", out _).ShouldBeFalse();
            row.TryGetProperty("epicName", out _).ShouldBeFalse();
        }

        using var epics = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/projects/{project.Id}/planning/epics", JsonOptions);
        epics!.RootElement.GetProperty("epics").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task EpicList_RowsCarryRollupCounts_EmptyEpicIsZeroed()
    {
        var project = await CreateProjectAsync();
        var used = await CreateEpicAsync(project.Id, "Used");
        var empty = await CreateEpicAsync(project.Id, "Empty");
        await CreateFeatureAsync(project.Id, "listed", "Listed");
        await AssignEpicAsync(project.Id, "listed", used.Id);
        await SetStatusAsync(project.Id, "listed", "ready");

        using var list = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/projects/{project.Id}/planning/epics", JsonOptions);

        var rows = list!.RootElement.GetProperty("epics").EnumerateArray()
            .ToDictionary(r => r.GetProperty("name").GetString()!);
        var usedCounts = rows["Used"].GetProperty("counts");
        usedCounts.GetProperty("ready").GetInt32().ShouldBe(1);
        usedCounts.GetProperty("draft").GetInt32().ShouldBe(0);
        usedCounts.GetProperty("done").GetInt32().ShouldBe(0);

        var emptyCounts = rows["Empty"].GetProperty("counts");
        emptyCounts.GetProperty("draft").GetInt32().ShouldBe(0);
        emptyCounts.GetProperty("ready").GetInt32().ShouldBe(0);
        emptyCounts.GetProperty("inProgress").GetInt32().ShouldBe(0);
        emptyCounts.GetProperty("review").GetInt32().ShouldBe(0);
        emptyCounts.GetProperty("done").GetInt32().ShouldBe(0);
        emptyCounts.GetProperty("awaitingHuman").GetInt32().ShouldBe(0);
        rows.ShouldNotContainKey("unassigned");
    }

    [Fact]
    public async Task ArchivedEpic_KeepsMemberGroupAndRowReference_EmptyOneHides()
    {
        var project = await CreateProjectAsync();
        var retired = await CreateEpicAsync(project.Id, "Retired");
        var ghost = await CreateEpicAsync(project.Id, "Ghost");
        await CreateFeatureAsync(project.Id, "kept-row", "Kept row");
        await AssignEpicAsync(project.Id, "kept-row", retired.Id);
        await ArchiveEpicAsync(project.Id, retired.Id);
        await ArchiveEpicAsync(project.Id, ghost.Id);

        using var queue = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/agent/projects/{project.Id}/planning/task-queue", JsonOptions);

        var groups = queue!.RootElement.GetProperty("groups").EnumerateArray().ToArray();
        groups.Length.ShouldBe(1);
        groups[0].GetProperty("name").GetString().ShouldBe("Retired");
        groups[0].GetProperty("archived").GetBoolean().ShouldBeTrue();
        groups[0].GetProperty("counts").GetProperty("draft").GetInt32().ShouldBe(1);

        using var board = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/projects/{project.Id}/planning/features", JsonOptions);
        board!.RootElement.EnumerateArray()
            .Single(r => r.GetProperty("slug").GetString() == "kept-row")
            .GetProperty("epicName").GetString().ShouldBe("Retired");
    }

    [Fact]
    public async Task SingleFeatureRead_ProjectsEpicOnFullAndRosterShapes()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "Platform");
        await CreateFeatureAsync(project.Id, "solo", "Solo");
        await AssignEpicAsync(project.Id, "solo", epic.Id);

        using var full = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/projects/{project.Id}/planning/features/solo", JsonOptions);
        full!.RootElement.GetProperty("epicId").GetGuid().ShouldBe(epic.Id);
        full.RootElement.GetProperty("epicName").GetString().ShouldBe("Platform");

        using var roster = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/projects/{project.Id}/planning/features/solo?includeArtifacts=false", JsonOptions);
        roster!.RootElement.GetProperty("epicId").GetGuid().ShouldBe(epic.Id);
        roster.RootElement.GetProperty("epicName").GetString().ShouldBe("Platform");
    }

    [Fact]
    public async Task Queue_DependencyEdgesRideRowsInsideEpicGroups()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "Platform");
        await CreateFeatureAsync(project.Id, "dep-work", "Dep work");
        await CreateFeatureAsync(project.Id, "dep-blocker", "Dep blocker");
        await AssignEpicAsync(project.Id, "dep-work", epic.Id);
        await AssignEpicAsync(project.Id, "dep-blocker", epic.Id);

        var add = await _client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/planning/features/dep-work/dependencies",
            new { BlockedBy = "dep-blocker" });
        add.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var queue = await _client.GetFromJsonAsync<JsonDocument>(
            $"/api/agent/projects/{project.Id}/planning/task-queue", JsonOptions);

        var platform = queue!.RootElement.GetProperty("groups").EnumerateArray()
            .Single(g => g.GetProperty("name").GetString() == "Platform");
        platform.GetProperty("counts").GetProperty("draft").GetInt32().ShouldBe(2);

        var work = queue.RootElement.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("slug").GetString() == "dep-work");
        work.GetProperty("blockedBy").EnumerateArray()
            .Single().GetString().ShouldBe("dep-blocker");
        work.GetProperty("isBlocked").GetBoolean().ShouldBeTrue();
        work.GetProperty("epicName").GetString().ShouldBe("Platform");
    }

    private async Task AssignEpicAsync(Guid projectId, string slug, Guid epicId)
    {
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<PlanningFeatureService>();
        await service.UpdateAsync(projectId, slug, null, null, null, epic: new EpicWrite(epicId));
    }

    private async Task SetStatusAsync(Guid projectId, string slug, string status)
    {
        var response = await _client.PutAsJsonAsync(
            $"/api/projects/{projectId}/planning/features/{slug}", new { Status = status });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task BringToDoneAsync(Guid projectId, string slug)
    {
        await SeedValidatedArtifactAsync(projectId, slug, "result");
        await SetStatusAsync(projectId, slug, "inProgress");
        await SetStatusAsync(projectId, slug, "review");
        await SetStatusAsync(projectId, slug, "done");
    }

    private async Task SeedValidatedArtifactAsync(Guid projectId, string slug, string kind)
    {
        var created = await _client.PostAsJsonAsync(
            $"/api/projects/{projectId}/planning/features/{slug}/artifacts",
            new { Kind = kind, Body = $"# {kind}" });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var artifact = await created.Content.ReadFromJsonAsync<ArtifactJson>(JsonOptions);
        var validated = await _client.PostAsync(
            $"/api/planning/artifacts/{artifact!.Id}/validate", null);
        validated.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<ProjectJson> CreateProjectAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/projects", new
        {
            Name = $"epic-proj-{Guid.NewGuid():N}",
            DiskPath = _projectDir,
            Description = (string?)null,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var project = await response.Content.ReadFromJsonAsync<ProjectJson>(JsonOptions);
        project.ShouldNotBeNull();
        return project!;
    }

    private async Task<EpicJson> CreateEpicAsync(Guid projectId, string name)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{projectId}/planning/epics", new { Name = name });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var epic = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        epic.ShouldNotBeNull();
        return epic!;
    }

    private async Task ArchiveEpicAsync(Guid projectId, Guid epicId)
    {
        var response = await _client.PostAsync(
            $"/api/projects/{projectId}/planning/epics/{epicId}/archive", null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task CreateFeatureAsync(Guid projectId, string slug, string title)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{projectId}/planning/features",
            new { Slug = slug, Title = title, Body = "" });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    public sealed record ProjectJson(Guid Id, string Name, string DiskPath, string Description);

    public sealed record EpicJson(Guid Id, Guid ProjectId, string Name);

    public sealed record ArtifactJson(Guid Id);
}

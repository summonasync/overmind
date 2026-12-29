using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shouldly;
using Xunit;

namespace Overmind.Api.Tests;

public sealed class PlanningFeatureOrderApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;
    private readonly string _sandboxDir;
    private readonly string _projectDir;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public PlanningFeatureOrderApiTests()
    {
        _client = _factory.CreateClient();
        _sandboxDir = Path.Combine(Path.GetTempPath(), $"overmind-feature-order-{Guid.NewGuid():N}");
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
    public async Task Reads_CarryEpicOrderForOrderedMembers_AndOmitTheKeyForUnorderedOnes()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id);
        var ordered = await CreateFeatureAsync(project.Id);
        var unordered = await CreateFeatureAsync(project.Id);
        await PutUpdateAsync(project.Id, ordered,
            new { setEpic = true, epicId = epic.Id, setOrder = true, epicOrder = 2 });
        await PutUpdateAsync(project.Id, unordered, new { setEpic = true, epicId = epic.Id });

        var board = JsonNode.Parse(await _client.GetStringAsync($"/api/projects/{project.Id}/planning/features"))!;
        board.AsArray().Single(r => r["slug"]!.GetValue<string>() == ordered)["epicOrder"]!
            .GetValue<int>().ShouldBe(2);
        var unorderedRow = board.AsArray()
            .Single(r => r["slug"]!.GetValue<string>() == unordered)!.AsObject();
        unorderedRow["epicId"]!.GetValue<string>().ShouldBe(epic.Id.ToString());
        unorderedRow.Select(p => p.Key).ShouldNotContain("epicOrder");

        var queue = JsonNode.Parse(
            await _client.GetStringAsync($"/api/agent/projects/{project.Id}/planning/task-queue"))!;
        queue["items"]!.AsArray()
            .Single(r => r["slug"]!.GetValue<string>() == ordered)["epicOrder"]!
            .GetValue<int>().ShouldBe(2);
        queue["items"]!.AsArray()
            .Single(r => r["slug"]!.GetValue<string>() == unordered)!.AsObject()
            .Select(p => p.Key).ShouldNotContain("epicOrder");

        var full = JsonNode.Parse(await _client.GetStringAsync(FeatureUrl(project.Id, ordered)))!;
        full["epicOrder"]!.GetValue<int>().ShouldBe(2);
        var roster = JsonNode.Parse(
            await _client.GetStringAsync(FeatureUrl(project.Id, ordered) + "?includeArtifacts=false"))!;
        roster["epicOrder"]!.GetValue<int>().ShouldBe(2);
    }

    [Fact]
    public async Task EpicLessRow_HoldsExactlyThePre289KeyList()
    {
        var project = await CreateProjectAsync();
        var slug = await CreateFeatureAsync(project.Id);

        var board = JsonNode.Parse(await _client.GetStringAsync($"/api/projects/{project.Id}/planning/features"))!;
        var row = board.AsArray().Single(r => r["slug"]!.GetValue<string>() == slug)!.AsObject();

        row.Select(p => p.Key).ShouldBe(
            [
                "slug", "title", "status", "priority", "version", "specStatus", "planStatus",
                "taskTotal", "taskDone", "taskCounts", "createdAt", "updatedAt", "isBlocked",
                "queuePosition", "claimedByAlias", "claimedByVendor", "claimedAt", "claimState",
                "claimedByHuman", "phase", "briefExcerpt", "openDirectiveCount", "lane",
                "laneHolder", "potentialOverlaps",
            ]);
    }

    [Fact]
    public async Task InEpicUnorderedRow_KeepsTheMembershipKeysWithoutAnOrderKey()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id);
        var slug = await CreateFeatureAsync(project.Id);
        await PutUpdateAsync(project.Id, slug, new { setEpic = true, epicId = epic.Id });

        var board = JsonNode.Parse(await _client.GetStringAsync($"/api/projects/{project.Id}/planning/features"))!;
        var row = board.AsArray().Single(r => r["slug"]!.GetValue<string>() == slug)!.AsObject();

        row.Select(p => p.Key).ShouldBe(
            [
                "slug", "title", "status", "priority", "version", "specStatus", "planStatus",
                "taskTotal", "taskDone", "taskCounts", "createdAt", "updatedAt", "isBlocked",
                "queuePosition", "claimedByAlias", "claimedByVendor", "claimedAt", "claimState",
                "claimedByHuman", "phase", "briefExcerpt", "openDirectiveCount", "lane",
                "laneHolder", "potentialOverlaps", "epicId", "epicName",
            ]);
    }

    [Fact]
    public async Task PutUpdate_OrderRidesTheEpicAssign_InOneCall()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id);
        var slug = await CreateFeatureAsync(project.Id);

        var response = await PutUpdateAsync(project.Id, slug,
            new { setEpic = true, epicId = epic.Id, setOrder = true, epicOrder = 4 });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var echoed = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        echoed["epicId"]!.GetValue<string>().ShouldBe(epic.Id.ToString());
        echoed["epicOrder"]!.GetValue<int>().ShouldBe(4);
        echoed["body"]!.GetValue<string>().ShouldContain("epic order set: 4");
    }

    [Fact]
    public async Task PutUpdate_SetOrderAlone_ClearsBackToFallback()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id);
        var slug = await CreateFeatureAsync(project.Id);
        await PutUpdateAsync(project.Id, slug,
            new { setEpic = true, epicId = epic.Id, setOrder = true, epicOrder = 4 });

        var clear = await PutUpdateAsync(project.Id, slug, new { setOrder = true });
        clear.StatusCode.ShouldBe(HttpStatusCode.OK, await clear.Content.ReadAsStringAsync());

        var feature = JsonNode.Parse(await _client.GetStringAsync(FeatureUrl(project.Id, slug)))!;
        feature["epicId"]!.GetValue<string>().ShouldBe(epic.Id.ToString());
        feature.AsObject().Select(p => p.Key).ShouldNotContain("epicOrder");
    }

    [Fact]
    public async Task PutUpdate_OrderWithoutEpic_IsRefusedWithEpicOrderWithoutEpic()
    {
        var project = await CreateProjectAsync();
        var slug = await CreateFeatureAsync(project.Id);

        var response = await PutUpdateAsync(project.Id, slug, new { setOrder = true, epicOrder = 3 });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemJson>(JsonOptions);
        problem!.Title.ShouldBe("EpicOrderWithoutEpic");
    }

    [Fact]
    public async Task PutUpdate_WithoutSetOrder_KeepsPositionUntouched()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id);
        var slug = await CreateFeatureAsync(project.Id);
        await PutUpdateAsync(project.Id, slug,
            new { setEpic = true, epicId = epic.Id, setOrder = true, epicOrder = 2 });

        var rename = await PutUpdateAsync(project.Id, slug, new { title = "Renamed" });
        rename.StatusCode.ShouldBe(HttpStatusCode.OK);

        var feature = JsonNode.Parse(await _client.GetStringAsync(FeatureUrl(project.Id, slug)))!;
        feature["epicOrder"]!.GetValue<int>().ShouldBe(2);
    }

    [Fact]
    public async Task AgentUpdate_SetOrder_SetsThePositionThroughTheAgentDoor()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id);
        var slug = await CreateFeatureAsync(project.Id);
        await _client.PostAsJsonAsync(
            $"/api/agent/projects/{project.Id}/planning/features/{slug}/update",
            new { logNote = "join epic", setEpic = true, epicId = epic.Id });

        var response = await _client.PostAsJsonAsync(
            $"/api/agent/projects/{project.Id}/planning/features/{slug}/update",
            new { logNote = "position 3", setOrder = true, epicOrder = 3 });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var feature = JsonNode.Parse(await _client.GetStringAsync(FeatureUrl(project.Id, slug)))!;
        feature["epicOrder"]!.GetValue<int>().ShouldBe(3);
    }

    private async Task<HttpResponseMessage> PutUpdateAsync(Guid projectId, string slug, object payload) =>
        await _client.PutAsJsonAsync(FeatureUrl(projectId, slug), payload);

    private string FeatureUrl(Guid projectId, string slug) =>
        $"/api/projects/{projectId}/planning/features/{slug}";

    private async Task<ProjectJson> CreateProjectAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/projects", new
        {
            Name = $"feature-order-{Guid.NewGuid():N}",
            DiskPath = _projectDir,
            Description = (string?)null,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var project = await response.Content.ReadFromJsonAsync<ProjectJson>(JsonOptions);
        project.ShouldNotBeNull();
        return project!;
    }

    private async Task<string> CreateFeatureAsync(Guid projectId)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{projectId}/planning/features",
            new { Title = $"Order feature {Guid.NewGuid():N}" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var feature = await response.Content.ReadFromJsonAsync<FeatureJson>(JsonOptions);
        feature.ShouldNotBeNull();
        return feature!.Slug;
    }

    private async Task<EpicJson> CreateEpicAsync(Guid projectId)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{projectId}/planning/epics",
            new { Name = $"Platform {Guid.NewGuid():N}" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var epic = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        epic.ShouldNotBeNull();
        return epic!;
    }

    public sealed record ProjectJson(Guid Id, string Name, string DiskPath, string Description);

    public sealed record EpicJson(Guid Id);

    public sealed record FeatureJson(string Slug);

    public sealed record ProblemJson(string? Title, int? Status, string? Detail);
}

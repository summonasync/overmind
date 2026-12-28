using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shouldly;
using Xunit;

namespace Overmind.Api.Tests;

public sealed class PlanningFeatureEpicDoorApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;
    private readonly string _sandboxDir;
    private readonly string _projectDir;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public PlanningFeatureEpicDoorApiTests()
    {
        _client = _factory.CreateClient();
        _sandboxDir = Path.Combine(Path.GetTempPath(), $"overmind-epic-door-{Guid.NewGuid():N}");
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
    public async Task PutUpdate_UnknownEpic_IsRefusedWithMissingEpic()
    {
        var project = await CreateProjectAsync();
        var slug = await CreateFeatureAsync(project.Id);

        var response = await PutUpdateAsync(project.Id, slug, new { setEpic = true, epicId = Guid.NewGuid() });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemJson>(JsonOptions);
        problem!.Title.ShouldBe("MissingEpic");
    }

    [Fact]
    public async Task PutUpdate_CrossProjectEpic_IsRefusedWithEpicProjectMismatch()
    {
        var project = await CreateProjectAsync();
        var other = await CreateProjectAsync();
        var slug = await CreateFeatureAsync(project.Id);
        var epic = await CreateEpicAsync(other.Id, "Foreign");

        var response = await PutUpdateAsync(project.Id, slug, new { setEpic = true, epicId = epic.Id });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemJson>(JsonOptions);
        problem!.Title.ShouldBe("EpicProjectMismatch");
    }

    [Fact]
    public async Task PutUpdate_ArchivedEpic_IsRefusedWithEpicArchived()
    {
        var project = await CreateProjectAsync();
        var slug = await CreateFeatureAsync(project.Id);
        var epic = await CreateEpicAsync(project.Id, "Retired");
        await ArchiveAsync(project.Id, epic.Id);

        var response = await PutUpdateAsync(project.Id, slug, new { setEpic = true, epicId = epic.Id });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemJson>(JsonOptions);
        problem!.Title.ShouldBe("EpicArchived");
    }

    [Fact]
    public async Task PutUpdate_AssignAndClear_RoundTripsWithoutFailure()
    {
        var project = await CreateProjectAsync();
        var slug = await CreateFeatureAsync(project.Id);
        var epic = await CreateEpicAsync(project.Id, "Platform");

        var assign = await PutUpdateAsync(project.Id, slug, new { setEpic = true, epicId = epic.Id });
        assign.StatusCode.ShouldBe(HttpStatusCode.OK, await assign.Content.ReadAsStringAsync());

        var clear = await PutUpdateAsync(project.Id, slug, new { setEpic = true });
        clear.StatusCode.ShouldBe(HttpStatusCode.OK, await clear.Content.ReadAsStringAsync());

        var reassign = await PutUpdateAsync(project.Id, slug, new { setEpic = true, epicId = epic.Id });
        reassign.StatusCode.ShouldBe(HttpStatusCode.OK, await reassign.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PutUpdate_WithoutSetEpic_KeepsMembershipUntouched()
    {
        var project = await CreateProjectAsync();
        var slug = await CreateFeatureAsync(project.Id);

        var rename = await PutUpdateAsync(project.Id, slug, new { title = "Renamed" });
        rename.StatusCode.ShouldBe(HttpStatusCode.OK);

        var unknownEpic = await PutUpdateAsync(project.Id, slug, new { setEpic = true, epicId = Guid.NewGuid() });
        unknownEpic.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<HttpResponseMessage> PutUpdateAsync(Guid projectId, string slug, object payload) =>
        await _client.PutAsJsonAsync($"/api/projects/{projectId}/planning/features/{slug}", payload);

    private async Task<ProjectJson> CreateProjectAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/projects", new
        {
            Name = $"epic-door-{Guid.NewGuid():N}",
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
            new { Title = $"Epic door feature {Guid.NewGuid():N}" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var feature = await response.Content.ReadFromJsonAsync<FeatureJson>(JsonOptions);
        feature.ShouldNotBeNull();
        return feature!.Slug;
    }

    private async Task<EpicJson> CreateEpicAsync(Guid projectId, string name)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{projectId}/planning/epics",
            new { Name = name });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var epic = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        epic.ShouldNotBeNull();
        return epic!;
    }

    private async Task ArchiveAsync(Guid projectId, Guid epicId)
    {
        var response = await _client.PostAsync(
            $"/api/projects/{projectId}/planning/epics/{epicId}/archive", null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    public sealed record ProjectJson(Guid Id, string Name, string DiskPath, string Description);

    public sealed record EpicJson(
        Guid Id, Guid ProjectId, string Name, string? Description, bool Archived,
        DateTime CreatedAt, DateTime UpdatedAt);

    public sealed record FeatureJson(string Slug, string Title, string Status);

    public sealed record ProblemJson(string? Title, int? Status, string? Detail);
}

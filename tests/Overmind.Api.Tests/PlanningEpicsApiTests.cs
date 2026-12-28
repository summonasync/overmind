using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shouldly;
using Xunit;

namespace Overmind.Api.Tests;

public sealed class PlanningEpicsApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;
    private readonly string _sandboxDir;
    private readonly string _projectDir;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public PlanningEpicsApiTests()
    {
        _client = _factory.CreateClient();
        _sandboxDir = Path.Combine(Path.GetTempPath(), $"overmind-epics-{Guid.NewGuid():N}");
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
    public async Task Create_Returns201WithTrimmedRowAndLocation()
    {
        var project = await CreateProjectAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics",
            new { Name = "  Platform  ", Description = "Cross-cutting platform work" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldNotBeNull();

        var row = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        row.ShouldNotBeNull();
        row.Id.ShouldNotBe(Guid.Empty);
        row.ProjectId.ShouldBe(project.Id);
        row.Name.ShouldBe("Platform");
        row.Description.ShouldBe("Cross-cutting platform work");
        row.Archived.ShouldBeFalse();

        response.Headers.Location!.ToString()
            .ShouldEndWith($"/api/projects/{project.Id}/planning/epics/{row.Id}");
    }

    [Fact]
    public async Task Create_BlankDescription_IsStoredAsNull()
    {
        var project = await CreateProjectAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics",
            new { Name = "Roadmap", Description = "   " });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var row = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        row!.Description.ShouldBeNull();
    }

    [Fact]
    public async Task Create_DescriptionOverLimitButUnderCeiling_IsKeptWholeWithWarning()
    {
        var project = await CreateProjectAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics",
            new { Name = "Roadmap", Description = new string('a', 2100) });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var row = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        row!.Description!.Length.ShouldBe(2100);
        row.Warnings.ShouldNotBeNull();
        row.Warnings.Single().Limit.ShouldBe(2000);
        row.Warnings.Single().Truncated.ShouldBeFalse();
        row.Warnings.Single().AcceptedLen.ShouldBe(2100);
        row.Warnings.Single().LostTailPreview.ShouldBeNull();
    }

    [Fact]
    public async Task Create_DescriptionPastCeiling_IsTruncatedWithLostTailPreview()
    {
        var project = await CreateProjectAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics",
            new { Name = "Roadmap", Description = new string('a', 2600) });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var row = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        row!.Description!.Length.ShouldBe(2400);
        row.Warnings.ShouldNotBeNull();
        row.Warnings.Single().Truncated.ShouldBeTrue();
        row.Warnings.Single().AcceptedLen.ShouldBe(2400);
        row.Warnings.Single().LostTailPreview!.Length.ShouldBe(50);
    }

    [Fact]
    public async Task Create_EmptyName_Returns400ValidationProblem()
    {
        var project = await CreateProjectAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics",
            new { Name = "" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemJson>(JsonOptions);
        problem!.Errors.ShouldContainKey("Name");
    }

    [Fact]
    public async Task Create_NameOverCap_Returns400ValidationProblem()
    {
        var project = await CreateProjectAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics",
            new { Name = new string('n', 201) });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemJson>(JsonOptions);
        problem!.Errors.ShouldContainKey("Name");
    }

    [Fact]
    public async Task Create_UnknownProject_Returns404()
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{Guid.NewGuid()}/planning/epics",
            new { Name = "Roadmap" });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemJson>(JsonOptions);
        problem!.Detail!.ShouldContain("was not found");
    }

    [Fact]
    public async Task List_ReturnsAllEpicsForProjectOrderedByName()
    {
        var project = await CreateProjectAsync();
        await CreateEpicAsync(project.Id, "Zebra");
        await CreateEpicAsync(project.Id, "Alpha");

        var rows = await _client.GetFromJsonAsync<EpicListJson>(
            $"/api/projects/{project.Id}/planning/epics", JsonOptions);

        rows!.Epics.Select(e => e.Name).ShouldBe(["Alpha", "Zebra"]);
    }

    [Fact]
    public async Task List_OtherProjectsEpics_AreInvisible()
    {
        var first = await CreateProjectAsync();
        var second = await CreateProjectAsync();
        await CreateEpicAsync(first.Id, "FirstEpic");

        var rows = await _client.GetFromJsonAsync<EpicListJson>(
            $"/api/projects/{second.Id}/planning/epics", JsonOptions);

        rows!.Epics.ShouldBeEmpty();
    }

    [Fact]
    public async Task List_ArchivedFilter_SplitsActiveAndArchivedRows()
    {
        var project = await CreateProjectAsync();
        var kept = await CreateEpicAsync(project.Id, "Kept");
        var retired = await CreateEpicAsync(project.Id, "Retired");
        await ArchiveAsync(project.Id, retired.Id);

        var all = await _client.GetFromJsonAsync<EpicListJson>(
            $"/api/projects/{project.Id}/planning/epics", JsonOptions);
        all!.Epics.Select(e => e.Name).OrderBy(n => n).ShouldBe(["Kept", "Retired"]);

        var active = await _client.GetFromJsonAsync<EpicListJson>(
            $"/api/projects/{project.Id}/planning/epics?archived=false", JsonOptions);
        active!.Epics.Single().Id.ShouldBe(kept.Id);

        var archived = await _client.GetFromJsonAsync<EpicListJson>(
            $"/api/projects/{project.Id}/planning/epics?archived=true", JsonOptions);
        archived!.Epics.Single().Id.ShouldBe(retired.Id);
        archived.Epics.Single().Archived.ShouldBeTrue();
    }

    [Fact]
    public async Task List_UnknownProject_Returns404()
    {
        var response = await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/planning/epics");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Patch_RenamesAndReplacesDescription()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "OldName", "Old text");

        var response = await _client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics/{epic.Id}",
            new { Name = "NewName", Description = "New text" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        row!.Name.ShouldBe("NewName");
        row.Description.ShouldBe("New text");
        row.Archived.ShouldBeFalse();
    }

    [Fact]
    public async Task Patch_WithoutDescription_ClearsIt()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "Roadmap", "Has text");

        var response = await _client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics/{epic.Id}",
            new { Name = "Roadmap" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        row!.Description.ShouldBeNull();
    }

    [Fact]
    public async Task Patch_UnknownEpic_Returns404()
    {
        var project = await CreateProjectAsync();

        var response = await _client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics/{Guid.NewGuid()}",
            new { Name = "NewName" });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemJson>(JsonOptions);
        problem!.Detail!.ShouldContain("was not found");
    }

    [Fact]
    public async Task Patch_EmptyName_Returns400ValidationProblem()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "Roadmap");

        var response = await _client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/planning/epics/{epic.Id}",
            new { Name = " " });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemJson>(JsonOptions);
        problem!.Errors.ShouldContainKey("Name");
    }

    [Fact]
    public async Task Archive_FlagsRowButKeepsItInStorage()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "Roadmap");

        var response = await _client.PostAsync(
            $"/api/projects/{project.Id}/planning/epics/{epic.Id}/archive", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        row!.Archived.ShouldBeTrue();
        row.Name.ShouldBe("Roadmap");

        var stillListed = await _client.GetFromJsonAsync<EpicListJson>(
            $"/api/projects/{project.Id}/planning/epics?archived=true", JsonOptions);
        stillListed!.Epics.Single().Id.ShouldBe(epic.Id);
    }

    [Fact]
    public async Task Archive_UnknownEpic_Returns404()
    {
        var project = await CreateProjectAsync();

        var response = await _client.PostAsync(
            $"/api/projects/{project.Id}/planning/epics/{Guid.NewGuid()}/archive", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_IsRefusedWith409AndTeachingCopy()
    {
        var project = await CreateProjectAsync();
        var epic = await CreateEpicAsync(project.Id, "Roadmap");

        var response = await _client.DeleteAsync(
            $"/api/projects/{project.Id}/planning/epics/{epic.Id}");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemJson>(JsonOptions);
        problem!.Title.ShouldBe("EpicDeleteRefused");
        var detail = problem.Detail!;
        detail.ShouldContain("archive");
        detail.ShouldContain(epic.Id.ToString());
    }

    private async Task<ProjectJson> CreateProjectAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/projects", new
        {
            Name = $"epics-proj-{Guid.NewGuid():N}",
            DiskPath = _projectDir,
            Description = (string?)null,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var project = await response.Content.ReadFromJsonAsync<ProjectJson>(JsonOptions);
        project.ShouldNotBeNull();
        return project!;
    }

    private async Task<EpicJson> CreateEpicAsync(Guid projectId, string name, string? description = null)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{projectId}/planning/epics",
            new { Name = name, Description = description });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var epic = await response.Content.ReadFromJsonAsync<EpicJson>(JsonOptions);
        epic.ShouldNotBeNull();
        return epic!;
    }

    private async Task<HttpResponseMessage> ArchiveAsync(Guid projectId, Guid epicId)
    {
        var response = await _client.PostAsync(
            $"/api/projects/{projectId}/planning/epics/{epicId}/archive", null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return response;
    }

    public sealed record ProjectJson(Guid Id, string Name, string DiskPath, string Description);

    public sealed record EpicJson(
        Guid Id,
        Guid ProjectId,
        string Name,
        string? Description,
        bool Archived,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        SoftCapWarningJson[]? Warnings = null);

    public sealed record EpicListJson(EpicJson[] Epics);

    public sealed record SoftCapWarningJson(
        [property: JsonPropertyName("accepted_len")] int AcceptedLen,
        [property: JsonPropertyName("limit")] int Limit,
        [property: JsonPropertyName("truncated")] bool Truncated,
        [property: JsonPropertyName("lost_tail_preview")] string? LostTailPreview);

    public sealed record ProblemJson(string? Title, int? Status, string? Detail);

    public sealed record ValidationProblemJson(Dictionary<string, string[]> Errors);
}

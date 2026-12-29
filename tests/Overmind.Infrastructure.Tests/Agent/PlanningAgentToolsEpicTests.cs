using System.Text.Json;
using NSubstitute;
using Overmind.Infrastructure.Agent;
using Overmind.Infrastructure.Agent.Routes;
using Overmind.Infrastructure.Grimoire;
using Shouldly;
using Xunit;

namespace Overmind.Infrastructure.Tests.Agent;

public sealed class PlanningAgentToolsEpicTests : IDisposable
{
    private readonly TempDatabase _temp = new();
    private readonly RecordingHandler _handler = new();

    [Fact]
    public async Task UpdateFeature_WithEpicId_SendsMembershipAssignToTheWire()
    {
        var registry = CreateRegistry();
        var projectId = Guid.NewGuid();
        var epicId = Guid.NewGuid();

        var result = await registry.InvokeAsync(
            "planning_update_feature",
            JsonSerializer.SerializeToElement(new { projectId, slug = "demo", logNote = "assign epic", epicId = epicId.ToString() }),
            default,
            CancellationToken.None);

        result.TryGetProperty("error", out _).ShouldBeFalse(result.GetRawText());
        var body = await _handler.BodyAsync();
        body.ShouldContain("\"setEpic\":true");
        body.ShouldContain($"\"epicId\":\"{epicId}\"");
    }

    [Fact]
    public async Task UpdateFeature_WithBlankEpicId_SendsAClearingMembershipWrite()
    {
        var registry = CreateRegistry();

        await registry.InvokeAsync(
            "planning_update_feature",
            JsonSerializer.SerializeToElement(new { projectId = Guid.NewGuid(), slug = "demo", logNote = "clear epic", epicId = "" }),
            default,
            CancellationToken.None);

        var body = await _handler.BodyAsync();
        body.ShouldContain("\"setEpic\":true");
        body.ShouldNotContain("epicId");
    }

    [Fact]
    public async Task UpdateFeature_WithoutEpicId_LeavesMembershipOutOfTheWire()
    {
        var registry = CreateRegistry();

        await registry.InvokeAsync(
            "planning_update_feature",
            JsonSerializer.SerializeToElement(new { projectId = Guid.NewGuid(), slug = "demo", logNote = "rename only", title = "New" }),
            default,
            CancellationToken.None);

        var body = await _handler.BodyAsync();
        body.ShouldNotContain("setEpic");
        body.ShouldNotContain("epicId");
    }

    [Fact]
    public async Task UpdateFeature_WithMalformedEpicId_IsRefusedBeforeAnyRequest()
    {
        var registry = CreateRegistry();

        var result = await registry.InvokeAsync(
            "planning_update_feature",
            JsonSerializer.SerializeToElement(new { projectId = Guid.NewGuid(), slug = "demo", logNote = "bad", epicId = "not-a-guid" }),
            default,
            CancellationToken.None);

        result.GetProperty("error").GetString()!.ShouldContain("'epicId'");
        _handler.Requested.ShouldBeNull();
    }

    [Fact]
    public async Task UpdateFeature_WithEpicOrder_SendsOrderWriteToTheWire()
    {
        var registry = CreateRegistry();

        var result = await registry.InvokeAsync(
            "planning_update_feature",
            JsonSerializer.SerializeToElement(new { projectId = Guid.NewGuid(), slug = "demo", logNote = "position 2", epicOrder = "2" }),
            default,
            CancellationToken.None);

        result.TryGetProperty("error", out _).ShouldBeFalse(result.GetRawText());
        var body = await _handler.BodyAsync();
        body.ShouldContain("\"setOrder\":true");
        body.ShouldContain("\"epicOrder\":2");
        body.ShouldNotContain("setEpic");
    }

    [Fact]
    public async Task UpdateFeature_WithBlankEpicOrder_SendsAClearingOrderWrite()
    {
        var registry = CreateRegistry();

        await registry.InvokeAsync(
            "planning_update_feature",
            JsonSerializer.SerializeToElement(new { projectId = Guid.NewGuid(), slug = "demo", logNote = "back to fallback", epicOrder = "" }),
            default,
            CancellationToken.None);

        var body = await _handler.BodyAsync();
        body.ShouldContain("\"setOrder\":true");
        body.ShouldNotContain("\"epicOrder\"");
    }

    [Fact]
    public async Task UpdateFeature_WithoutEpicOrder_LeavesOrderOutOfTheWire()
    {
        var registry = CreateRegistry();

        await registry.InvokeAsync(
            "planning_update_feature",
            JsonSerializer.SerializeToElement(new { projectId = Guid.NewGuid(), slug = "demo", logNote = "rename only", title = "New" }),
            default,
            CancellationToken.None);

        var body = await _handler.BodyAsync();
        body.ShouldNotContain("setOrder");
        body.ShouldNotContain("epicOrder");
    }

    [Fact]
    public async Task UpdateFeature_WithMalformedEpicOrder_IsRefusedBeforeAnyRequest()
    {
        var registry = CreateRegistry();

        var result = await registry.InvokeAsync(
            "planning_update_feature",
            JsonSerializer.SerializeToElement(new { projectId = Guid.NewGuid(), slug = "demo", logNote = "bad", epicOrder = "second" }),
            default,
            CancellationToken.None);

        result.GetProperty("error").GetString()!.ShouldContain("'epicOrder'");
        _handler.Requested.ShouldBeNull();
    }

    [Fact]
    public async Task CreateEpic_PostsToTheProjectEpicsDoor()
    {
        var registry = CreateRegistry();
        var projectId = Guid.NewGuid();

        var result = await registry.InvokeAsync(
            "planning_create_epic",
            JsonSerializer.SerializeToElement(new { projectId, name = "  Platform  ", description = "Cross-cutting" }),
            default,
            CancellationToken.None);

        result.TryGetProperty("error", out _).ShouldBeFalse(result.GetRawText());
        _handler.Requested!.Method!.Method.ShouldBe("POST");
        _handler.Requested.RequestUri!.AbsolutePath.ShouldBe($"/api/projects/{projectId}/planning/epics");
        var body = await _handler.BodyAsync();
        body.ShouldContain("\"name\":\"Platform\"");
        body.ShouldContain("\"description\":\"Cross-cutting\"");
    }

    [Fact]
    public async Task ListEpics_QueriesTheProjectEpicsDoorWithTheArchivedFilter()
    {
        var registry = CreateRegistry();
        var projectId = Guid.NewGuid();

        var result = await registry.InvokeAsync(
            "planning_list_epics",
            JsonSerializer.SerializeToElement(new { projectId, archived = true }),
            default,
            CancellationToken.None);

        result.TryGetProperty("error", out _).ShouldBeFalse(result.GetRawText());
        _handler.Requested!.Method!.Method.ShouldBe("GET");
        _handler.Requested.RequestUri!.AbsolutePath.ShouldBe($"/api/projects/{projectId}/planning/epics");
        _handler.Requested.RequestUri.Query.ShouldBe("?archived=true");
    }

    [Fact]
    public async Task ArchiveEpic_PostsTheArchiveDoorOfTheNamedEpic()
    {
        var registry = CreateRegistry();
        var projectId = Guid.NewGuid();
        var epicId = Guid.NewGuid();

        var result = await registry.InvokeAsync(
            "planning_archive_epic",
            JsonSerializer.SerializeToElement(new { projectId, epicId = epicId.ToString() }),
            default,
            CancellationToken.None);

        result.TryGetProperty("error", out _).ShouldBeFalse(result.GetRawText());
        _handler.Requested!.Method!.Method.ShouldBe("POST");
        _handler.Requested.RequestUri!.AbsolutePath.ShouldBe($"/api/projects/{projectId}/planning/epics/{epicId}/archive");
    }

    [Fact]
    public async Task RenameEpic_PatchesTheEpicDoorWithTheTrimmedName()
    {
        var registry = CreateRegistry();
        var projectId = Guid.NewGuid();
        var epicId = Guid.NewGuid();

        var result = await registry.InvokeAsync(
            "planning_rename_epic",
            JsonSerializer.SerializeToElement(new { projectId, epicId = epicId.ToString(), name = "  Platform 2.0  " }),
            default,
            CancellationToken.None);

        result.TryGetProperty("error", out _).ShouldBeFalse(result.GetRawText());
        _handler.Requested!.Method!.Method.ShouldBe("PATCH");
        _handler.Requested.RequestUri!.AbsolutePath.ShouldBe($"/api/projects/{projectId}/planning/epics/{epicId}");
        var body = await _handler.BodyAsync();
        body.ShouldContain("\"name\":\"Platform 2.0\"");
        body.ShouldNotContain("description");
    }

    [Fact]
    public async Task RenameEpic_RidesTheCurrentDescriptionThroughTheReplaceDoor()
    {
        var projectId = Guid.NewGuid();
        var epicId = Guid.NewGuid();
        _handler.Responder = request => request.Method == HttpMethod.Get
            ? $"{{\"epics\":[{{\"id\":\"{epicId}\",\"projectId\":\"{projectId}\",\"name\":\"Platform\",\"description\":\"Cross-cutting\",\"archived\":false}}]}}"
            : "{}";
        var registry = CreateRegistry();

        var result = await registry.InvokeAsync(
            "planning_rename_epic",
            JsonSerializer.SerializeToElement(new { projectId, epicId = epicId.ToString(), name = "Platform 2.0" }),
            default,
            CancellationToken.None);

        result.TryGetProperty("error", out _).ShouldBeFalse(result.GetRawText());
        var body = await _handler.BodyAsync();
        body.ShouldContain("\"name\":\"Platform 2.0\"");
        body.ShouldContain("\"description\":\"Cross-cutting\"");
    }

    [Fact]
    public async Task RenameEpic_WithBlankName_IsRefusedBeforeAnyRequest()
    {
        var registry = CreateRegistry();

        var result = await registry.InvokeAsync(
            "planning_rename_epic",
            JsonSerializer.SerializeToElement(new { projectId = Guid.NewGuid(), epicId = Guid.NewGuid().ToString(), name = "  " }),
            default,
            CancellationToken.None);

        result.GetProperty("error").GetString()!.ShouldContain("'name'");
        _handler.Requested.ShouldBeNull();
    }

    [Fact]
    public void Build_ListsTheEpicFamilyAmongPlanningTools()
    {
        var registry = CreateRegistry();

        var names = registry.Specs.Select(spec => spec.Name).ToList();
        names.ShouldContain("planning_create_epic");
        names.ShouldContain("planning_list_epics");
        names.ShouldContain("planning_archive_epic");
        names.ShouldContain("planning_rename_epic");
    }

    private AgentToolRegistry CreateRegistry()
    {
        var http = new HttpClient(_handler) { BaseAddress = new Uri("http://127.0.0.1:1") };
        var state = new EmbeddedAgentSessionState();
        state.Set(Guid.NewGuid());
        return new AgentToolRegistry(
            new AgentLoopbackClient(http), state, Substitute.For<IGrimoireMemoryClient>(),
            new ConversationMessageStore(_temp.CreateContext()),
            new AgentRouteRecorder(new AgentRouteMemoryStore()));
    }

    public void Dispose() => _temp.Dispose();

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Requested { get; private set; }

        public Func<HttpRequestMessage, string>? Responder { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requested = request;
            return await Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(Responder?.Invoke(request) ?? "{}", System.Text.Encoding.UTF8, "application/json")
            });
        }

        public async Task<string> BodyAsync()
        {
            Requested.ShouldNotBeNull();
            return await Requested.Content!.ReadAsStringAsync();
        }
    }
}

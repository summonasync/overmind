using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Overmind.Mcp;

namespace Overmind.Mcp.Planning;

using static Overmind.Mcp.Planning.PlanningToolResponses;

[McpServerToolType]
public sealed class PlanningEpicTools
{
    private readonly OvermindApiClient _api;
    private readonly MutationGuard _mutations;
    private readonly ProjectResolver _projects;

    public PlanningEpicTools(OvermindApiClient api, MutationGuard mutations, ProjectResolver projects)
    {
        _api = api;
        _mutations = mutations;
        _projects = projects;
    }

    [McpServerTool(Name = "planning_create_epic", Destructive = false, Idempotent = false)]
    [Description("Creates an epic on the project board; features join via planning_update_feature epicId.")]
    public async Task<JsonElement> CreateEpic(
        [Description("Epic name.")] string name,
        [Description("Optional description.")] string? description = null,
        [Description("Optional project id.")] Guid? projectId = null,
        [Description(OperationIdDescription)] Guid? operationId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new McpException("name is required: the epic's display name on the board.");
        }

        var payload = new JsonObject { ["name"] = name.Trim() };
        if (!string.IsNullOrWhiteSpace(description))
        {
            payload["description"] = description.Trim();
        }

        var resolved = await _projects.ResolveAsync(projectId, create: false, "for the working directory", ct);
        return await _mutations.SendAsync(() => _api.PostAsync(
            $"/api/projects/{resolved}/planning/epics",
            payload,
            ct, operationId), readback: null, ct);
    }

    [McpServerTool(Name = "planning_list_epics", ReadOnly = true, Idempotent = true)]
    [Description("Lists the project's epics: ids, names, archive flags.")]
    public async Task<JsonElement> ListEpics(
        [Description("Optional project id.")] Guid? projectId = null,
        [Description("Optional archived filter.")] bool? archived = null,
        CancellationToken ct = default)
    {
        var resolved = await _projects.ResolveAsync(projectId, create: false, "for the working directory", ct);
        var url = $"/api/projects/{resolved}/planning/epics";
        if (archived is { } filter)
        {
            url += $"?archived={(filter ? "true" : "false")}";
        }

        return await Guarded(() => _api.GetAsync(url, ct));
    }

    [McpServerTool(Name = "planning_archive_epic", Destructive = false, Idempotent = false)]
    [Description("Archives an epic; hard delete does not exist. Assigned features keep the reference.")]
    public async Task<JsonElement> ArchiveEpic(
        [Description("Epic id from planning_list_epics.")] Guid epicId,
        [Description("Optional project id.")] Guid? projectId = null,
        [Description(OperationIdDescription)] Guid? operationId = null,
        CancellationToken ct = default)
    {
        var resolved = await _projects.ResolveAsync(projectId, create: false, "for the working directory", ct);
        return await _mutations.SendAsync(() => _api.PostAsync(
            $"/api/projects/{resolved}/planning/epics/{epicId}/archive",
            new { },
            ct, operationId), readback: null, ct);
    }

    [McpServerTool(Name = "planning_rename_epic", Destructive = false, Idempotent = true)]
    [Description("Renames an epic; the current description rides along, the rename never wipes it.")]
    public async Task<JsonElement> RenameEpic(
        [Description("Epic id from planning_list_epics.")] Guid epicId,
        [Description("New epic name.")] string name,
        [Description("Optional project id.")] Guid? projectId = null,
        [Description(OperationIdDescription)] Guid? operationId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new McpException("name is required: the epic's display name on the board.");
        }

        var resolved = await _projects.ResolveAsync(projectId, create: false, "for the working directory", ct);
        var description = await DescriptionOfAsync(resolved, epicId, ct);
        var payload = new JsonObject { ["name"] = name.Trim() };
        if (description is { } carried)
        {
            payload["description"] = carried;
        }

        return await _mutations.SendAsync(() => _api.PatchAsync(
            $"/api/projects/{resolved}/planning/epics/{epicId}",
            payload,
            ct, operationId), readback: null, ct);
    }

    private async Task<string?> DescriptionOfAsync(Guid projectId, Guid epicId, CancellationToken ct)
    {
        var epics = await Guarded(() => _api.GetAsync($"/api/projects/{projectId}/planning/epics", ct));
        if (epics.ValueKind != JsonValueKind.Object ||
            !epics.TryGetProperty("epics", out var rows) ||
            rows.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var epic = rows.EnumerateArray()
            .FirstOrDefault(row => Guid.TryParse(StringOrNullOf(row, "id"), out var id) && id == epicId);
        return StringOrNullOf(epic, "description");
    }

    private static string? StringOrNullOf(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

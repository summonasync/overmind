using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Overmind.Mcp;

namespace Overmind.Mcp.Planning;

using static Overmind.Mcp.Planning.PlanningToolResponses;

[McpServerToolType]
public sealed class PlanningEstimateTools
{
    private const string DoorSource = "agent";

    private static readonly string[] EstimateKeys =
    [
        "estimateHours", "estimateSize", "estimateBucket", "estimatedAt", "estimatedBy", "estimateBand"
    ];

    private static readonly string[] TaskTargetKeys = ["kind", "order", "body"];

    private readonly OvermindApiClient _api;
    private readonly MutationGuard _mutations;
    private readonly PlanningArtifactAliasResolver _aliases;
    private readonly ProjectResolver _projects;

    public PlanningEstimateTools(
        OvermindApiClient api,
        MutationGuard mutations,
        PlanningArtifactAliasResolver aliases,
        ProjectResolver projects)
    {
        _api = api;
        _mutations = mutations;
        _aliases = aliases;
        _projects = projects;
    }

    [McpServerTool(Name = "planning_set_estimate", Destructive = false, Idempotent = false)]
    [Description("Sets, updates or clears an estimate on a feature, or on one of its tasks via alias/artifactId. The write replaces the whole triple — an omitted member is cleared.")]
    public async Task<JsonElement> SetEstimate(
        [Description("Feature slug of the card to estimate.")] string slug,
        [Description("Optional project id.")] Guid? projectId = null,
        [Description("Hours, one decimal, above 0 up to 100000; omit to clear.")] double? hours = null,
        [Description("T-shirt size: XS, S, M, L or XL; omit to clear.")] string? size = null,
        [Description("Augur bucket key, validated host-side; omit to clear.")] string? bucket = null,
        [Description("True nulls the whole triple; pass it alone.")] bool clear = false,
        [Description("Task alias instead of the feature: <slug>/T<order>.")] string? alias = null,
        [Description("Task artifact GUID; slug still required.")] Guid? artifactId = null,
        [Description("Why the estimate moved — feature target only.")] string? logNote = null,
        [Description(OperationIdDescription)] Guid? operationId = null,
        CancellationToken ct = default)
    {
        var carriesValues = hours is not null || size is not null || bucket is not null;
        if (clear == carriesValues)
        {
            throw new McpException(clear
                ? "clear=true nulls the whole triple — pass it alone, without hours, size or bucket."
                : "An estimate write carries hours, size or bucket, or clear=true to null the triple.");
        }

        var targetsTask = alias is not null || artifactId is not null;
        if (targetsTask && !string.IsNullOrWhiteSpace(logNote))
        {
            throw new McpException(
                "logNote is accepted on the feature target only — a task estimate already writes its " +
                "old → new line to the feature log, and a separate why belongs to planning_append_log.");
        }

        var resolved = await _projects.ResolveAsync(projectId, create: false, "for the working directory", ct);
        return targetsTask
            ? await WriteTaskAsync(resolved, slug, alias, artifactId, hours, size, bucket, operationId, ct)
            : await WriteFeatureAsync(resolved, slug, hours, size, bucket, clear, logNote, operationId, ct);
    }

    private async Task<JsonElement> WriteFeatureAsync(
        Guid projectId, string slug,
        double? hours, string? size, string? bucket, bool clear,
        string? logNote, Guid? operationId, CancellationToken ct)
    {
        var note = string.IsNullOrWhiteSpace(logNote)
            ? clear ? "estimate cleared" : "estimate set"
            : logNote.Trim();

        var payload = EstimatePayload(hours, size, bucket);
        payload["logNote"] = note;

        var echo = await _mutations.SendAsync(() => _api.PostAsync(
            $"/api/agent/projects/{projectId}/planning/features/{Uri.EscapeDataString(slug)}/update",
            payload,
            ct, operationId), FeatureLogReadback(projectId, slug, note), ct);

        return EstimateEcho(echo, new JsonObject
        {
            ["target"] = "feature",
            ["slug"] = slug,
        });
    }

    private async Task<JsonElement> WriteTaskAsync(
        Guid projectId, string slug, string? alias, Guid? artifactId,
        double? hours, string? size, string? bucket,
        Guid? operationId, CancellationToken ct)
    {
        var id = await _aliases.AddressArtifactAsync(artifactId, projectId, alias, ct);
        var artifact = await Guarded(() => _api.GetAsync($"/api/agent/planning/artifacts/{id}", ct));

        // The single-task door is the upsert route and it takes a body: resending the stored one
        // byte-for-byte keeps EstimateWrites as the only thing the host mutates (an identical body
        // with no logNote never reaches UpdateBody).
        var payload = EstimatePayload(hours, size, bucket);
        foreach (var key in TaskTargetKeys)
        {
            payload[key] = JsonNode.Parse(Required(artifact, key).GetRawText());
        }

        payload["source"] = DoorSource;

        var echo = await _mutations.SendAsync(() => _api.PostAsync(
            $"/api/agent/projects/{projectId}/planning/features/{Uri.EscapeDataString(slug)}/artifacts",
            payload,
            ct, operationId), readback: null, ct);

        return EstimateEcho(echo, new JsonObject
        {
            ["target"] = "task",
            ["slug"] = slug,
            ["artifactId"] = id.ToString(),
        });
    }

    private static JsonObject EstimatePayload(double? hours, string? size, string? bucket) =>
        new()
        {
            ["setEstimate"] = true,
            ["estimateHours"] = hours,
            ["estimateSize"] = size?.Trim(),
            ["estimateBucket"] = bucket?.Trim(),
        };

    private static JsonElement EstimateEcho(JsonElement door, JsonObject head)
    {
        if (door.TryGetProperty("status", out var status))
        {
            head["status"] = JsonNode.Parse(status.GetRawText());
        }

        if (door.TryGetProperty("version", out var version))
        {
            head["version"] = JsonNode.Parse(version.GetRawText());
        }

        foreach (var key in new[] { "kind", "order" })
        {
            if (door.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null)
            {
                head[key] = JsonNode.Parse(value.GetRawText());
            }
        }

        foreach (var key in EstimateKeys)
        {
            head[key] = door.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null
                ? JsonNode.Parse(value.GetRawText())
                : null;
        }

        if (door.TryGetProperty("warnings", out var warnings) &&
            warnings.ValueKind == JsonValueKind.Array &&
            warnings.GetArrayLength() > 0)
        {
            head["warnings"] = JsonNode.Parse(warnings.GetRawText());
        }

        CarryReplayedFlag(head, door);
        return head.Deserialize<JsonElement>();
    }

    private static JsonElement Required(JsonElement payload, string key) =>
        payload.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null
            ? value
            : throw new McpException($"The artifact read returned no '{key}' — the estimate write cannot address the task door.");
}

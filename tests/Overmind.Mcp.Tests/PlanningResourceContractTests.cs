using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Overmind.Core;
using Overmind.Host.Api.Contracts;
using Shouldly;
using Xunit;

namespace Overmind.Mcp.Tests;

public class PlanningResourceContractTests : McpSessionTestBase
{
    protected override void RegisterRoutes(StubOvermindApi stub)
    {
        RegisterDefaultRoutes(stub);
        RegisterPlanningRoutes(stub);
    }

    [Fact]
    public async Task ResourceTemplates_ContainTheThreePlanningUris()
    {
        var response = await Driver.CallAsync("resources/templates/list", new JsonObject());

        var templates = response["result"]!["resourceTemplates"]!.AsArray()
            .Select(t => t!["uriTemplate"]!.GetValue<string>())
            .ToArray();

        templates.ShouldContain("overmind://projects/{id}/planning/features");
        templates.ShouldContain("overmind://projects/{id}/planning/features/{slug}");
        templates.ShouldContain("overmind://projects/{id}/planning/features/{slug}/current");
    }

    [Fact]
    public async Task PlanningBoardResource_RendersOneLinePerFeature()
    {
        var response = await Driver.ReadResourceAsync($"overmind://projects/{Canned.ProjectId}/planning/features");

        var text = Canned.ResourceText(response);
        text.ShouldContain("- demo-feature [inProgress] — Demo feature · tasks 1/2 · spec validated · plan draft");
        text.ShouldContain("- draft-one [draft] — Draft one · tasks 0/0 · spec none · plan none");

        FindRequest("GET", $"/api/agent/projects/{Canned.ProjectId}/planning/features");
    }

    [Fact]
    public async Task PlanningBoardResource_GroupsRowsUnderTheirEpic()
    {
        Stub.RouteGet($"/api/agent/projects/{Canned.ProjectId}/planning/features", EpicBoardJson);

        var text = Canned.ResourceText(await Driver.ReadResourceAsync(
            $"overmind://projects/{Canned.ProjectId}/planning/features"));

        var platform = text.IndexOf("## Epic: Platform\n", StringComparison.Ordinal);
        var first = text.IndexOf("- epic-b [ready] — Epic b · tasks 1/2 · spec validated · plan draft", StringComparison.Ordinal);
        var second = text.IndexOf("- epic-a [draft] — Epic a · order 3 · tasks 0/0 · spec none · plan none", StringComparison.Ordinal);
        var unassigned = text.IndexOf("## No epic\n", StringComparison.Ordinal);
        var loose = text.IndexOf("- loose [draft] — Loose · tasks 0/0 · spec none · plan none", StringComparison.Ordinal);

        platform.ShouldBeGreaterThanOrEqualTo(0);
        first.ShouldBeGreaterThan(platform);
        second.ShouldBeGreaterThan(first);
        unassigned.ShouldBeGreaterThan(second);
        loose.ShouldBeGreaterThan(unassigned);
    }

    private static readonly Guid EpicBoardEpicId = new("11111111-1111-1111-1111-111111111111");

    private static readonly DateTime EpicBoardStamp = new(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc);

    private static readonly JsonSerializerOptions EpicBoardWireOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private static readonly string EpicBoardJson = JsonSerializer.Serialize(
        new[]
        {
            EpicRow("epic-b", "Epic b", PlanningFeatureStatus.Ready, 1, PlanningArtifactStatus.Validated,
                PlanningArtifactStatus.Draft, 1, 2, EpicBoardEpicId, "Platform"),
            EpicRow("loose", "Loose", PlanningFeatureStatus.Draft, 2, null, null, 0, 0),
            EpicRow("epic-a", "Epic a", PlanningFeatureStatus.Draft, 3, null, null, 0, 0, EpicBoardEpicId, "Platform", 3)
        },
        EpicBoardWireOptions);

    private static PlanningFeatureBoardItem EpicRow(
        string slug, string title, PlanningFeatureStatus status, int queuePosition,
        PlanningArtifactStatus? specStatus, PlanningArtifactStatus? planStatus, int taskDone, int taskTotal,
        Guid? epicId = null, string? epicName = null, int? epicOrder = null) =>
        new(slug, title, status, FeaturePriority.P2, 1, specStatus, planStatus, taskTotal, taskDone,
            new PlanningTaskCounts(0, 0, 0, taskDone, 0), EpicBoardStamp, EpicBoardStamp, false, queuePosition,
            null, null, null, null, false, "drafting", null, 0,
            EpicId: epicId, EpicName: epicName, EpicOrder: epicOrder);

    [Fact]
    public async Task PlanningFeatureResource_RendersSectionsInOrder()
    {
        var response = await Driver.ReadResourceAsync(
            $"overmind://projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}");

        var text = Canned.ResourceText(response);
        text.ShouldStartWith("# Demo feature");
        text.ShouldContain("Ship the demo.");

        var spec = text.IndexOf("## Spec", StringComparison.Ordinal);
        var plan = text.IndexOf("## Plan", StringComparison.Ordinal);
        var tasks = text.IndexOf("## Tasks", StringComparison.Ordinal);
        var firstTask = text.IndexOf("### 01. Build the domain", StringComparison.Ordinal);
        var secondTask = text.IndexOf("### 02. Wire the API", StringComparison.Ordinal);
        spec.ShouldBeGreaterThan(0);
        plan.ShouldBeGreaterThan(spec);
        tasks.ShouldBeGreaterThan(plan);
        firstTask.ShouldBeGreaterThan(tasks);
        secondTask.ShouldBeGreaterThan(firstTask);

        text.ShouldContain("Status: done · Review: light");
        text.ShouldContain("Status: inProgress · Review: hard");
        text.ShouldNotContain("## Result");
    }

    [Fact]
    public async Task PlanningCurrentResource_TaskState_PrefixesTheTaskBody()
    {
        var response = await Driver.ReadResourceAsync(
            $"overmind://projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}/current");

        var text = Canned.ResourceText(response);
        text.ShouldStartWith("Current task: demo-feature #02 [inProgress]");
        text.ShouldContain("Warnings: plan not validated");
        text.ShouldContain("Wire the API");
        text.ShouldContain("Expose the endpoints.");
    }

    [Fact]
    public async Task PlanningCurrentResource_HeldState_LeadsWithHeld()
    {
        var response = await Driver.ReadResourceAsync(
            $"overmind://projects/{Canned.ProjectId}/planning/features/{Canned.PlanningHeldSlug}/current");

        Canned.ResourceText(response).ShouldStartWith("HELD: 2 in review — awaiting review completion.");
    }

    [Fact]
    public async Task PlanningCurrentResource_StopState_LeadsWithTheStopLine()
    {
        var response = await Driver.ReadResourceAsync(
            $"overmind://projects/{Canned.ProjectId}/planning/features/{Canned.PlanningStopSlug}/current");

        Canned.ResourceText(response).ShouldStartWith("STOP: spec awaits human validation");
    }

    [Fact]
    public async Task PlanningCurrentResource_EmptyState_LeadsWithNothingToDo()
    {
        var response = await Driver.ReadResourceAsync(
            $"overmind://projects/{Canned.ProjectId}/planning/features/{Canned.PlanningEmptySlug}/current");

        Canned.ResourceText(response).ShouldStartWith("NOTHING TO DO: All tasks are done");
    }

    [Fact]
    public async Task PlanningFeatureResource_UnknownFeature_MapsToResourceNotFound()
    {
        var response = await Driver.ReadResourceAsync(
            $"overmind://projects/{Canned.ProjectId}/planning/features/no-such-feature");

        var error = response["error"];
        error.ShouldNotBeNull("expected a JSON-RPC error, got: " + response.ToJsonString());
        error!["code"]!.GetValue<long>().ShouldBe(-32002);
    }
}

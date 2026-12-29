using System.Text.Json.Nodes;
using Shouldly;
using Xunit;

namespace Overmind.Mcp.Tests;

public sealed class PlanningEpicToolContractTests : McpSessionTestBase
{
    private const string EpicRowJson =
        """{"id":"e1111111-1111-1111-1111-111111111111","projectId":"%PROJECT%","name":"Platform","description":"Cross-cutting","archived":false,"createdAt":"2026-12-28T10:00:00Z","updatedAt":"2026-12-28T10:00:00Z"}""";

    protected override void RegisterRoutes(StubOvermindApi stub)
    {
        RegisterDefaultRoutes(stub);
        RegisterPlanningRoutes(stub);
        stub.Route(
            "POST",
            $"/api/projects/{Canned.ProjectId}/planning/epics",
            req =>
            {
                var submitted = JsonNode.Parse(req.Body)!;
                var row = new JsonObject
                {
                    ["id"] = "e1111111-1111-1111-1111-111111111111",
                    ["projectId"] = Canned.ProjectId.ToString(),
                    ["name"] = submitted["name"]!.GetValue<string>(),
                    ["description"] = submitted["description"]?.GetValue<string>(),
                    ["archived"] = false,
                    ["createdAt"] = "2026-12-28T10:00:00Z",
                    ["updatedAt"] = "2026-12-28T10:00:00Z"
                };
                return new StubOvermindApi.Response(201, row.ToJsonString());
            });
        stub.RouteGet(
            $"/api/projects/{Canned.ProjectId}/planning/epics",
            $$"""{"epics":[{{EpicRowJson.Replace("%PROJECT%", Canned.ProjectId.ToString())}}]}""");
        stub.Route(
            "POST",
            $"/api/projects/{Canned.ProjectId}/planning/epics/[^/]+/archive",
            200,
            EpicRowJson.Replace("%PROJECT%", Canned.ProjectId.ToString())
                .Replace("\"archived\":false", "\"archived\":true"));
        stub.Route(
            "PATCH",
            $"/api/projects/{Canned.ProjectId}/planning/epics/[^/]+",
            req =>
            {
                var submitted = JsonNode.Parse(req.Body)!;
                var row = new JsonObject
                {
                    ["id"] = "e1111111-1111-1111-1111-111111111111",
                    ["projectId"] = Canned.ProjectId.ToString(),
                    ["name"] = submitted["name"]!.GetValue<string>(),
                    ["archived"] = false,
                    ["createdAt"] = "2026-12-28T10:00:00Z",
                    ["updatedAt"] = "2026-12-28T11:00:00Z"
                };
                if (submitted["description"] is { } description)
                {
                    row["description"] = description.GetValue<string>();
                }

                return new StubOvermindApi.Response(200, row.ToJsonString());
            });
    }

    [Fact]
    public async Task CreateEpic_PostsNameAndDescriptionToTheHumanDoor()
    {
        var response = await Driver.CallToolAsync("planning_create_epic", new JsonObject
        {
            ["name"] = "  Platform  ",
            ["description"] = "Cross-cutting"
        });

        response["result"]!["isError"].ShouldBeNull();
        var request = FindRequest("POST", $"/api/projects/{Canned.ProjectId}/planning/epics");
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body["name"]!.GetValue<string>().ShouldBe("Platform");
        body["description"]!.GetValue<string>().ShouldBe("Cross-cutting");
    }

    [Fact]
    public async Task ListEpics_ReadsTheProjectEpicsDoorWithoutFilter()
    {
        var response = await Driver.CallToolAsync("planning_list_epics", new JsonObject());

        response["result"]!["isError"].ShouldBeNull();
        FindRequest("GET", $"/api/projects/{Canned.ProjectId}/planning/epics");
    }

    [Fact]
    public async Task ListEpics_PassesTheArchivedFilterAsAQuery()
    {
        await Driver.CallToolAsync("planning_list_epics", new JsonObject { ["archived"] = true });

        var request = FindRequest("GET", $"/api/projects/{Canned.ProjectId}/planning/epics");
        request.Query.ShouldBe("archived=true");
    }

    [Fact]
    public async Task ArchiveEpic_PostsTheArchiveDoorOfTheNamedEpic()
    {
        var epicId = Guid.Parse("e1111111-1111-1111-1111-111111111111");
        var response = await Driver.CallToolAsync("planning_archive_epic", new JsonObject
        {
            ["epicId"] = epicId.ToString()
        });

        response["result"]!["isError"].ShouldBeNull();
        FindRequest("POST", $"/api/projects/{Canned.ProjectId}/planning/epics/{epicId}/archive");
    }

    [Fact]
    public async Task RenameEpic_PatchesTheEpicDoorWithTheCurrentDescriptionRidingAlong()
    {
        var epicId = Guid.Parse("e1111111-1111-1111-1111-111111111111");
        var response = await Driver.CallToolAsync("planning_rename_epic", new JsonObject
        {
            ["epicId"] = epicId.ToString(),
            ["name"] = "  Platform 2.0  "
        });

        response["result"]!["isError"].ShouldBeNull();
        var request = FindRequest("PATCH", $"/api/projects/{Canned.ProjectId}/planning/epics/{epicId}");
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body["name"]!.GetValue<string>().ShouldBe("Platform 2.0");
        body["description"]!.GetValue<string>().ShouldBe("Cross-cutting");
    }

    [Fact]
    public async Task RenameEpic_WhenTheEpicCarriesNoDescription_SendsNameOnly()
    {
        var epicId = Guid.Parse("e1111111-1111-1111-1111-111111111111");
        Stub.RouteGet(
            $"/api/projects/{Canned.ProjectId}/planning/epics",
            $$"""{"epics":[{{EpicRowJson.Replace("%PROJECT%", Canned.ProjectId.ToString()).Replace(",\"description\":\"Cross-cutting\"", string.Empty)}}]}""");

        var response = await Driver.CallToolAsync("planning_rename_epic", new JsonObject
        {
            ["epicId"] = epicId.ToString(),
            ["name"] = "Platform 2.0"
        });

        response["result"]!["isError"].ShouldBeNull();
        var request = FindRequest("PATCH", $"/api/projects/{Canned.ProjectId}/planning/epics/{epicId}");
        JsonNode.Parse(request.Body)!.AsObject().Select(pair => pair.Key).ShouldBe(["name"]);
    }

    [Fact]
    public async Task RenameEpic_WithBlankName_IsRefusedBeforeAnyWire()
    {
        var response = await Driver.CallToolAsync("planning_rename_epic", new JsonObject
        {
            ["epicId"] = "e1111111-1111-1111-1111-111111111111",
            ["name"] = "   "
        });

        var result = response["result"];
        result.ShouldNotBeNull("expected a JSON-RPC result, got: " + response.ToJsonString());
        result!["isError"]!.GetValue<bool>().ShouldBeTrue("expected a tool error, got: " + response.ToJsonString());
        Stub.Requests.ShouldNotContain(r =>
            r.Path.Contains("/planning/epics", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UpdateFeature_WithEpicId_SendsTheMembershipAssign()
    {
        var epicId = Guid.Parse("e1111111-1111-1111-1111-111111111111");
        var response = await Driver.CallToolAsync("planning_update_feature", new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["logNote"] = "assign epic",
            ["epicId"] = epicId.ToString()
        });

        response["result"]!["isError"].ShouldBeNull();
        var request = FindRequest("POST", $"/api/agent/projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}/update");
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body["setEpic"]!.GetValue<bool>().ShouldBeTrue();
        body["epicId"]!.GetValue<string>().ShouldBe(epicId.ToString());
        body["logNote"]!.GetValue<string>().ShouldBe("assign epic");
    }

    [Fact]
    public async Task UpdateFeature_WithBlankEpicId_SendsAClearingMembershipWrite()
    {
        await Driver.CallToolAsync("planning_update_feature", new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["logNote"] = "clear epic",
            ["epicId"] = ""
        });

        var request = FindRequest("POST", $"/api/agent/projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}/update");
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body["setEpic"]!.GetValue<bool>().ShouldBeTrue();
        body.ContainsKey("epicId").ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateFeature_WithoutEpicId_LeavesMembershipUntouched()
    {
        await Driver.CallToolAsync("planning_update_feature", new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["logNote"] = "rename only",
            ["title"] = "Renamed"
        });

        var request = FindRequest("POST", $"/api/agent/projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}/update");
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body.ContainsKey("setEpic").ShouldBeFalse();
        body.ContainsKey("epicId").ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateFeature_WithMalformedEpicId_IsRefusedBeforeTheWire()
    {
        var response = await Driver.CallToolAsync("planning_update_feature", new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["logNote"] = "bad id",
            ["epicId"] = "not-a-guid"
        });

        var result = response["result"];
        result.ShouldNotBeNull("expected a JSON-RPC result, got: " + response.ToJsonString());
        result!["isError"]!.GetValue<bool>().ShouldBeTrue("expected a tool error, got: " + response.ToJsonString());
        Stub.Requests.ShouldNotContain(r =>
            r.Method == "POST" && r.Path.EndsWith("/update", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UpdateFeature_WithEpicOrder_SendsTheOrderWrite()
    {
        var response = await Driver.CallToolAsync("planning_update_feature", new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["logNote"] = "position 2",
            ["epicOrder"] = "2"
        });

        response["result"]!["isError"].ShouldBeNull();
        var request = FindRequest("POST", $"/api/agent/projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}/update");
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body["setOrder"]!.GetValue<bool>().ShouldBeTrue();
        body["epicOrder"]!.GetValue<int>().ShouldBe(2);
        body.ContainsKey("setEpic").ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateFeature_WithBlankEpicOrder_SendsAClearingOrderWrite()
    {
        await Driver.CallToolAsync("planning_update_feature", new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["logNote"] = "back to fallback",
            ["epicOrder"] = ""
        });

        var request = FindRequest("POST", $"/api/agent/projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}/update");
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body["setOrder"]!.GetValue<bool>().ShouldBeTrue();
        body.ContainsKey("epicOrder").ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateFeature_WithoutEpicOrder_LeavesOrderOutOfTheWire()
    {
        await Driver.CallToolAsync("planning_update_feature", new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["logNote"] = "rename only",
            ["title"] = "Renamed"
        });

        var request = FindRequest("POST", $"/api/agent/projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}/update");
        var body = JsonNode.Parse(request.Body)!.AsObject();
        body.ContainsKey("setOrder").ShouldBeFalse();
        body.ContainsKey("epicOrder").ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateFeature_WithMalformedEpicOrder_IsRefusedBeforeTheWire()
    {
        var response = await Driver.CallToolAsync("planning_update_feature", new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["logNote"] = "bad order",
            ["epicOrder"] = "second"
        });

        var result = response["result"];
        result.ShouldNotBeNull("expected a JSON-RPC result, got: " + response.ToJsonString());
        result!["isError"]!.GetValue<bool>().ShouldBeTrue("expected a tool error, got: " + response.ToJsonString());
        Stub.Requests.ShouldNotContain(r =>
            r.Method == "POST" && r.Path.EndsWith("/update", StringComparison.Ordinal));
    }
}

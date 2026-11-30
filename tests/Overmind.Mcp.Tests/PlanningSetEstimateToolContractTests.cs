using System.Text.Json.Nodes;
using Shouldly;
using Xunit;

namespace Overmind.Mcp.Tests;

public class PlanningSetEstimateToolContractTests : McpSessionTestBase
{
    private static readonly string UpdatePath =
        $"/api/agent/projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}/update";

    private static readonly string ArtifactsPath =
        $"/api/agent/projects/{Canned.ProjectId}/planning/features/{Canned.PlanningSlug}/artifacts";

    private static readonly string TaskReadPath = $"/api/agent/planning/artifacts/{Canned.PlanningTaskTwoId}";

    private const string StoredTaskBody =
        "# Wire the endpoints\n\n<goal>Expose the planning endpoints.</goal>\n\n<acceptance-criteria>\n- [ ] done\n</acceptance-criteria>";

    protected override void RegisterRoutes(StubOvermindApi stub)
    {
        RegisterDefaultRoutes(stub);
        RegisterPlanningRoutes(stub);

        stub.Route("POST", UpdatePath, req =>
        {
            var submitted = JsonNode.Parse(req.Body)!;
            var echo = new JsonObject
            {
                ["slug"] = Canned.PlanningSlug,
                ["status"] = "inProgress",
                ["version"] = 8,
                ["updatedAt"] = "2026-11-30T09:00:00Z",
                ["bodyChars"] = 1200,
                ["logNote"] = submitted["logNote"]!.GetValue<string>(),
            };
            CopyEstimate(submitted, echo);
            return new StubOvermindApi.Response(200, echo.ToJsonString());
        });

        stub.Route("GET", TaskReadPath, 200, new JsonObject
        {
            ["id"] = Canned.PlanningTaskTwoId.ToString(),
            ["kind"] = "task",
            ["status"] = "inProgress",
            ["version"] = 3,
            ["order"] = 2,
            ["updatedAt"] = "2026-11-29T07:30:00Z",
            ["brief"] = "Wire the endpoints",
            ["body"] = StoredTaskBody,
            ["blockedBy"] = new JsonArray(1),
        }.ToJsonString());

        stub.Route("POST", ArtifactsPath, req =>
        {
            var submitted = JsonNode.Parse(req.Body)!;
            var echo = new JsonObject
            {
                ["id"] = Canned.PlanningTaskTwoId.ToString(),
                ["kind"] = submitted["kind"]!.GetValue<string>(),
                ["status"] = "inProgress",
                ["order"] = submitted["order"]!.GetValue<int>(),
                ["version"] = 3,
                ["body"] = submitted["body"]!.GetValue<string>(),
                ["log"] = new JsonArray(),
            };
            CopyEstimate(submitted, echo);
            return new StubOvermindApi.Response(200, echo.ToJsonString());
        });
    }

    [Fact]
    public async Task PlanningSetEstimate_Parameters_PinTheDoorShape()
    {
        var response = await Driver.ListToolsAsync();

        var tool = response["result"]!["tools"]!.AsArray()
            .Single(t => t!["name"]!.GetValue<string>() == "planning_set_estimate")!;

        tool["description"]!.GetValue<string>().ShouldBe(
            "Sets, updates or clears an estimate on a feature, or on one of its tasks via " +
            "alias/artifactId. The write replaces the whole triple — an omitted member is cleared.");

        var schema = tool["inputSchema"]!;
        var properties = schema["properties"]!.AsObject();
        properties.Select(pair => pair.Key).OrderBy(key => key, StringComparer.Ordinal).ToList().ShouldBe(
            ["alias", "artifactId", "bucket", "clear", "hours", "logNote", "operationId", "projectId", "size", "slug"]);

        properties["slug"]!["description"]!.GetValue<string>()
            .ShouldBe("Feature slug of the card to estimate.");
        properties["hours"]!["description"]!.GetValue<string>()
            .ShouldBe("Hours, one decimal, above 0 up to 100000; omit to clear.");
        properties["size"]!["description"]!.GetValue<string>()
            .ShouldBe("T-shirt size: XS, S, M, L or XL; omit to clear.");
        properties["bucket"]!["description"]!.GetValue<string>()
            .ShouldBe("Augur bucket key, validated host-side; omit to clear.");
        properties["clear"]!["description"]!.GetValue<string>()
            .ShouldBe("True nulls the whole triple; pass it alone.");
        properties["alias"]!["description"]!.GetValue<string>()
            .ShouldBe("Task alias instead of the feature: <slug>/T<order>.");
        properties["artifactId"]!["description"]!.GetValue<string>()
            .ShouldBe("Task artifact GUID; slug still required.");
        properties["logNote"]!["description"]!.GetValue<string>()
            .ShouldBe("Why the estimate moved — feature target only.");
        properties["operationId"]!["description"]!.GetValue<string>()
            .ShouldBe("Optional idempotency GUID for a replay-safe retry.");

        properties["hours"]!["type"]!.ToJsonString().ShouldContain("number");
        properties["clear"]!["type"]!.ToJsonString().ShouldContain("boolean");
        properties["artifactId"]!["type"]!.ToJsonString().ShouldContain("string");

        schema["required"]!.AsArray().Select(node => node!.GetValue<string>()).ToList().ShouldBe(["slug"]);

        var section = ContractsDoc.Section("planning_set_estimate");
        section.ShouldContain("The write replaces the whole triple");
        section.ShouldContain("may not be combined with values");
        section.ShouldContain("resends its body byte-for-byte");
        section.ShouldContain("never reaches UpdateBody");
        section.ShouldContain("the host 409 naming the holder");
        section.ShouldContain("the CLI twins of this door");
    }

    [Fact]
    public async Task PlanningSetEstimate_FeatureDoor_SendsTheFlagWithTheWholeTriple()
    {
        var response = await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["hours"] = 16,
            ["size"] = "m",
        });

        response["result"]!["isError"].ShouldBeNull();

        var submitted = JsonNode.Parse(FindRequest("POST", UpdatePath).Body!)!;
        submitted["setEstimate"]!.GetValue<bool>().ShouldBeTrue();
        submitted["estimateHours"]!.GetValue<double>().ShouldBe(16);
        submitted["estimateSize"]!.GetValue<string>().ShouldBe("m");
        submitted.AsObject().ContainsKey("estimateBucket").ShouldBeTrue();
        submitted["estimateBucket"].ShouldBeNull();
        submitted["logNote"]!.GetValue<string>().ShouldBe("estimate set");

        var echo = JsonNode.Parse(Canned.ToolResultText(response))!.AsObject();
        echo["target"]!.GetValue<string>().ShouldBe("feature");
        echo["slug"]!.GetValue<string>().ShouldBe(Canned.PlanningSlug);
        echo["version"]!.GetValue<int>().ShouldBe(8);
        echo["estimateSize"]!.GetValue<string>().ShouldBe("m");
        echo["estimateHours"]!.GetValue<double>().ShouldBe(16);
        echo.Select(pair => pair.Key).ToList().ShouldBe(
            ["target", "slug", "status", "version", "estimateHours", "estimateSize", "estimateBucket",
                "estimatedAt", "estimatedBy", "estimateBand"]);
    }

    [Fact]
    public async Task PlanningSetEstimate_XsSize_ReachesTheDoorUntouched()
    {
        var response = await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["size"] = "xs",
        });

        response["result"]!["isError"].ShouldBeNull();

        var submitted = JsonNode.Parse(FindRequest("POST", UpdatePath).Body!)!;
        submitted["estimateSize"]!.GetValue<string>().ShouldBe("xs");
    }

    [Fact]
    public async Task PlanningSetEstimate_FeatureCarriesBandAndProvenanceFromTheDoor()
    {
        Stub.Route("POST", UpdatePath, 200, new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["status"] = "inProgress",
            ["version"] = 9,
            ["estimateHours"] = null,
            ["estimateSize"] = "L",
            ["estimateBucket"] = "ui-std",
            ["estimatedAt"] = "2026-11-30T09:12:00Z",
            ["estimatedBy"] = "billy",
            ["estimateBand"] = new JsonObject
            {
                ["min"] = 24,
                ["max"] = 24,
                ["typical"] = 24,
                ["basis"] = "BucketCell",
            },
        }.ToJsonString());

        var response = await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["size"] = "L",
            ["bucket"] = "ui-custom",
            ["logNote"] = "planner re-groom after the split",
        });

        var echo = JsonNode.Parse(Canned.ToolResultText(response))!.AsObject();
        echo["estimateBand"]!["min"]!.GetValue<double>().ShouldBe(24);
        echo["estimateBand"]!["max"]!.GetValue<double>().ShouldBe(24);
        echo["estimateBand"]!["typical"]!.GetValue<double>().ShouldBe(24);
        echo["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("BucketCell");
        echo["estimatedBy"]!.GetValue<string>().ShouldBe("billy");
        echo["estimatedAt"]!.GetValue<string>().ShouldBe("2026-11-30T09:12:00Z");
        echo["estimateHours"].ShouldBeNull();

        JsonNode.Parse(FindRequest("POST", UpdatePath).Body!)!["logNote"]!.GetValue<string>()
            .ShouldBe("planner re-groom after the split");
    }

    [Fact]
    public async Task ReadProjections_EstimateKeys_RideTheDefaultPayloads()
    {
        Stub.RouteGet(
            $"/api/agent/projects/{Canned.ProjectId}/planning/features",
            """
            [{"slug":"demo-feature","title":"Demo","status":"inProgress","priority":"p1","version":8,
              "estimateHours":null,"estimateSize":"M","estimateBucket":"ui-std",
              "estimatedAt":"2026-11-30T09:00:00Z","estimatedBy":"billy",
              "estimateBand":{"min":8,"max":48,"typical":16,"basis":"SizeTable"}}]
            """);
        Stub.Route(
            "GET",
            $"/api/agent/projects/{Canned.ProjectId}/planning/task-queue",
            200,
            """
            {"items":[{"slug":"demo-feature","title":"Demo","priority":"p1","status":"inProgress",
                       "estimateSize":"M","estimateBand":{"min":8,"max":48,"typical":16,"basis":"SizeTable"}}]}
            """);
        Stub.Route("GET", TaskReadPath, 200, new JsonObject
        {
            ["id"] = Canned.PlanningTaskTwoId.ToString(),
            ["kind"] = "task",
            ["status"] = "inProgress",
            ["version"] = 3,
            ["order"] = 2,
            ["body"] = "# T2\n",
            ["estimateSize"] = "S",
            ["estimatedBy"] = "billy",
        }.ToJsonString());

        var board = JsonNode.Parse(Canned.ToolResultText(await Driver.CallToolAsync(
            "planning_list_features", new JsonObject { ["projectId"] = Canned.ProjectId.ToString() })))!
            .AsArray().Single()!;
        board["estimateSize"]!.GetValue<string>().ShouldBe("M");
        board["estimateBucket"]!.GetValue<string>().ShouldBe("ui-std");
        board["estimateBand"]!["typical"]!.GetValue<double>().ShouldBe(16);
        board["estimatedAt"]!.GetValue<string>().ShouldBe("2026-11-30T09:00:00Z");
        board["estimateHours"].ShouldBeNull();

        var queue = JsonNode.Parse(Canned.ToolResultText(await Driver.CallToolAsync(
            "planning_task_queue", new JsonObject { ["projectId"] = Canned.ProjectId.ToString() })))!["items"]!
            .AsArray().Single()!;
        queue["estimateSize"]!.GetValue<string>().ShouldBe("M");
        queue["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("SizeTable");

        var task = JsonNode.Parse(Canned.ToolResultText(await Driver.CallToolAsync(
            "planning_read_artifact",
            new JsonObject
            {
                ["projectId"] = Canned.ProjectId.ToString(),
                ["artifactId"] = Canned.PlanningTaskTwoId.ToString(),
            })))!.AsObject();
        task["estimateSize"]!.GetValue<string>().ShouldBe("S");
        task["estimatedBy"]!.GetValue<string>().ShouldBe("billy");
    }

    [Fact]
    public async Task PlanningSetEstimate_ClearFlag_NullsTheWholeTriple()
    {
        var response = await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["clear"] = true,
        });

        response["result"]!["isError"].ShouldBeNull();

        var submitted = JsonNode.Parse(FindRequest("POST", UpdatePath).Body!)!;
        submitted["setEstimate"]!.GetValue<bool>().ShouldBeTrue();
        foreach (var key in new[] { "estimateHours", "estimateSize", "estimateBucket" })
        {
            submitted[key].ShouldBeNull();
        }

        submitted["logNote"]!.GetValue<string>().ShouldBe("estimate cleared");
    }

    [Theory]
    [InlineData(true, true, false, "clear=true nulls the whole triple")]
    [InlineData(false, false, false, "carries hours, size or bucket, or clear=true")]
    public async Task PlanningSetEstimate_WriteShapeViolations_NeverReachTheHost(
        bool clear, bool hours, bool size, string expectedText)
    {
        var arguments = new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["clear"] = clear,
        };

        if (hours)
        {
            arguments["hours"] = 12;
        }

        if (size)
        {
            arguments["size"] = "M";
        }

        var text = ToolErrorText(await Driver.CallToolAsync("planning_set_estimate", arguments));

        text.ShouldContain(expectedText);
        Stub.Requests.ShouldNotContain(r => r.Method == "POST" && r.Path == UpdatePath);
    }

    [Fact]
    public async Task PlanningSetEstimate_TaskAlias_ResendsTheStoredBodyAndWritesNoArtifactLogNote()
    {
        var response = await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["alias"] = $"{Canned.PlanningSlug}/T2",
            ["size"] = "S",
        });

        response["result"]!["isError"].ShouldBeNull();

        Stub.Requests.ShouldContain(r => r.Method == "GET" && r.Path == TaskReadPath);
        var submitted = JsonNode.Parse(FindRequest("POST", ArtifactsPath).Body!)!;
        submitted["body"]!.GetValue<string>().ShouldBe(StoredTaskBody);
        submitted["kind"]!.GetValue<string>().ShouldBe("task");
        submitted["order"]!.GetValue<int>().ShouldBe(2);
        submitted["source"]!.GetValue<string>().ShouldBe("agent");
        submitted["setEstimate"]!.GetValue<bool>().ShouldBeTrue();
        submitted["estimateSize"]!.GetValue<string>().ShouldBe("S");
        submitted.AsObject().ContainsKey("logNote").ShouldBeFalse();

        var echo = JsonNode.Parse(Canned.ToolResultText(response))!.AsObject();
        echo["target"]!.GetValue<string>().ShouldBe("task");
        echo["artifactId"]!.GetValue<string>().ShouldBe(Canned.PlanningTaskTwoId.ToString());
        echo["kind"]!.GetValue<string>().ShouldBe("task");
        echo["order"]!.GetValue<int>().ShouldBe(2);
        echo["estimateSize"]!.GetValue<string>().ShouldBe("S");
    }

    [Fact]
    public async Task PlanningSetEstimate_LogNoteOnATaskTarget_IsRefusedNotIgnored()
    {
        var text = ToolErrorText(await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["alias"] = $"{Canned.PlanningSlug}/T2",
            ["size"] = "M",
            ["logNote"] = "a why that has no home on this door",
        }));

        text.ShouldContain("logNote is accepted on the feature target only");
        text.ShouldContain("planning_append_log");
        Stub.Requests.ShouldNotContain(r => r.Method == "POST" && r.Path == ArtifactsPath);
    }

    [Fact]
    public async Task PlanningSetEstimate_TaskByArtifactId_AddressesTheSameRow()
    {
        var response = await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["artifactId"] = Canned.PlanningTaskTwoId.ToString(),
            ["clear"] = true,
        });

        response["result"]!["isError"].ShouldBeNull();

        var submitted = JsonNode.Parse(FindRequest("POST", ArtifactsPath).Body!)!;
        submitted["kind"]!.GetValue<string>().ShouldBe("task");
        submitted["body"]!.GetValue<string>().ShouldBe(StoredTaskBody);
        submitted["estimateSize"].ShouldBeNull();
    }

    [Fact]
    public async Task PlanningSetEstimate_ForeignClaimHolder_SurfacesTheHolderAndTheFix()
    {
        Stub.Route(
            "POST",
            UpdatePath,
            409,
            """
            {"title":"FeatureClaimHeld","status":409,
             "detail":"Feature 'demo-feature': claim held by Rex by claude (alive). The claim acts as a mutation lock.",
             "fix":"Coordinate with Rex by claude in the feature's lane wave room and have the holder release via planning_unclaim_feature."}
            """);

        var text = ToolErrorText(await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["size"] = "M",
        }));

        text.ShouldContain("claim held by Rex by claude");
        text.ShouldContain(". Fix: Coordinate with Rex by claude");
    }

    [Fact]
    public async Task PlanningSetEstimate_AcceptedDoor_AnswersTheEchoWithoutError()
    {
        var response = await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = Canned.PlanningSlug,
            ["size"] = "XL",
            ["bucket"] = "qa-auto",
        });

        response["result"]!["isError"].ShouldBeNull();

        var submitted = JsonNode.Parse(FindRequest("POST", UpdatePath).Body!)!;
        submitted["estimateSize"]!.GetValue<string>().ShouldBe("XL");
        submitted["estimateBucket"]!.GetValue<string>().ShouldBe("qa-auto");
        submitted["estimateHours"].ShouldBeNull();
    }

    [Fact]
    public async Task PlanningSetEstimate_UnknownSlug_CarriesTheHostRemediationText()
    {
        Stub.Route(
            "POST",
            $"/api/agent/projects/{Canned.ProjectId}/planning/features/999-nope/update",
            404,
            """{"title":"FeatureNotFound","status":404,"detail":"Feature '999-nope' was not found."}""");

        var text = ToolErrorText(await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["projectId"] = Canned.ProjectId.ToString(),
            ["slug"] = "999-nope",
            ["size"] = "M",
        }));

        text.ShouldContain("Feature '999-nope' was not found");
        Stub.Requests.Count(r => r.Method == "POST" && r.Path == ArtifactsPath).ShouldBe(0);
    }

    [Fact]
    public async Task PlanningSetEstimate_AliasWithoutProjectPin_ResolvesThroughTheWorkingDirectory()
    {
        var response = await Driver.CallToolAsync("planning_set_estimate", new JsonObject
        {
            ["slug"] = Canned.PlanningSlug,
            ["alias"] = $"{Canned.PlanningSlug}/T2",
            ["hours"] = 4,
        });

        response["result"]!["isError"].ShouldBeNull();
        Stub.Requests.ShouldContain(r => r.Method == "POST" && r.Path == ArtifactsPath);
    }

    private static string ToolErrorText(JsonNode response)
    {
        var result = response["result"];
        result.ShouldNotBeNull("expected a JSON-RPC result, got: " + response.ToJsonString());
        result!["isError"]!.GetValue<bool>().ShouldBeTrue("expected a tool error, got: " + response.ToJsonString());
        return result["content"]!.AsArray().First()!["text"]!.GetValue<string>();
    }

    private static void CopyEstimate(JsonNode submitted, JsonObject echo)
    {
        foreach (var key in new[] { "estimateHours", "estimateSize", "estimateBucket" })
        {
            echo[key] = submitted[key]?.DeepClone();
        }

        echo["estimatedAt"] = "2026-11-30T09:00:00Z";
        echo["estimatedBy"] = "billy";
        echo["estimateBand"] = submitted["estimateHours"] is null
            ? null
            : new JsonObject { ["min"] = 16, ["max"] = 96, ["typical"] = 32, ["basis"] = "Hours" };
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shouldly;
using Xunit;

namespace Overmind.Api.Tests;

// Feature 275/T2: estimate writes over both planning doors, additive projection keys, the
// estimate-sizes settings door and the project display mode. Raw JsonNode reads everywhere —
// the contract is about which keys appear in the payload, not about typed DTOs.
public sealed class EstimateApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public EstimateApiTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task PutFeature_SizeAndBucket_RoundTripsWithBucketCellBand()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "est-m", "Est M");

        var response = await _client.PutAsJsonAsync(FeatureUrl(project.Id, "est-m"), new
        {
            SetEstimate = true,
            EstimateSize = "M",
            EstimateBucket = "ui-custom",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        row["estimateSize"]!.GetValue<string>().ShouldBe("M");
        row["estimateBucket"]!.GetValue<string>().ShouldBe("ui-custom");
        row["estimatedBy"]!.GetValue<string>().ShouldBe("ui");
        row["estimatedAt"]!.GetValue<string>().ShouldEndWith("Z");
        var band = row["estimateBand"]!;
        band["min"]!.GetValue<double>().ShouldBe(32);
        band["max"]!.GetValue<double>().ShouldBe(32);
        band["typical"]!.GetValue<double>().ShouldBe(32);
        band["basis"]!.GetValue<string>().ShouldBe("bucketCell");
        row["estimateHours"].ShouldBeNull();

        var read = await GetJsonAsync(FeatureUrl(project.Id, "est-m"));
        read["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("bucketCell");
        read["body"]!.GetValue<string>().ShouldContain("estimate set: M · ui-custom by ui");
    }

    [Fact]
    public async Task PostFeature_WithEstimate_CarriesBandInCreatedResponse()
    {
        var project = await CreateProjectAsync();

        var response = await _client.PostAsJsonAsync($"/api/projects/{project.Id}/planning/features", new
        {
            Slug = "born-estimated",
            Title = "Born estimated",
            EstimateHours = 20.5,
            SetEstimate = true,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var row = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        row["estimateHours"]!.GetValue<double>().ShouldBe(20.5);
        row["estimateBand"]!["min"]!.GetValue<double>().ShouldBe(20.5);
        row["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("hours");
    }

    [Fact]
    public async Task PutFeature_UnknownSize_400NamesTheAllowedSet()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "bad-size", "Bad size");

        var response = await _client.PutAsJsonAsync(FeatureUrl(project.Id, "bad-size"), new
        {
            SetEstimate = true,
            EstimateSize = "XXL",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("XS, S, M, L, XL");
    }

    [Fact]
    public async Task PutFeature_XsSize_ResolvesTheXsBandFromTheSeedTable()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "est-xs", "Est XS");

        var response = await _client.PutAsJsonAsync(FeatureUrl(project.Id, "est-xs"), new
        {
            SetEstimate = true,
            EstimateSize = "xs",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        row["estimateSize"]!.GetValue<string>().ShouldBe("XS");
        var band = row["estimateBand"]!;
        band["min"]!.GetValue<double>().ShouldBe(2);
        band["max"]!.GetValue<double>().ShouldBe(12);
        band["typical"]!.GetValue<double>().ShouldBe(4);
        band["basis"]!.GetValue<string>().ShouldBe("sizeTable");
    }

    [Fact]
    public async Task PutFeature_XsWithBucket_CollapsesToTheSeedCell()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "est-xs-bucket", "Est XS bucket");

        var response = await _client.PutAsJsonAsync(FeatureUrl(project.Id, "est-xs-bucket"), new
        {
            SetEstimate = true,
            EstimateSize = "XS",
            EstimateBucket = "domain",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var band = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["estimateBand"]!;
        band["min"]!.GetValue<double>().ShouldBe(12);
        band["typical"]!.GetValue<double>().ShouldBe(12);
        band["basis"]!.GetValue<string>().ShouldBe("bucketCell");
    }

    [Fact]
    public async Task PutFeature_UnknownBucket_400NamesTheAllowedSet()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "bad-bucket", "Bad bucket");

        var response = await _client.PutAsJsonAsync(FeatureUrl(project.Id, "bad-bucket"), new
        {
            SetEstimate = true,
            EstimateBucket = "kitchen-sink",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("ba-workshop");
        body.ShouldContain("qa-regression");
    }

    [Fact]
    public async Task PutFeature_HoursOutOfRange_400()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "bad-hours", "Bad hours");

        var response = await _client.PutAsJsonAsync(FeatureUrl(project.Id, "bad-hours"), new
        {
            SetEstimate = true,
            EstimateHours = -4,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("outside the accepted range");
    }

    [Fact]
    public async Task PutFeature_ExplicitNulls_ClearFieldsAndStampProvenance()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "clearer", "Clearer");
        await _client.PutAsJsonAsync(FeatureUrl(project.Id, "clearer"), new
        {
            SetEstimate = true,
            EstimateSize = "L",
            EstimateBucket = "domain",
        });

        var clear = await _client.PutAsJsonAsync(FeatureUrl(project.Id, "clearer"), new
        {
            SetEstimate = true,
            EstimateSize = (string?)null,
            EstimateBucket = (string?)null,
            EstimatedBy = "sarah-chen",
        });

        clear.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = JsonNode.Parse(await clear.Content.ReadAsStringAsync())!;
        row["estimateSize"].ShouldBeNull();
        row["estimateBucket"].ShouldBeNull();
        row["estimateHours"].ShouldBeNull();
        row["estimatedAt"].ShouldBeNull();
        row["estimateBand"].ShouldBeNull();
        row["estimatedBy"]!.GetValue<string>().ShouldBe("sarah-chen");

        var read = await GetJsonAsync(FeatureUrl(project.Id, "clearer"));
        read["body"]!.GetValue<string>().ShouldContain("estimate cleared (was L · domain) by sarah-chen");
    }

    [Fact]
    public async Task PutFeature_SameValuesDifferentAuthor_LogStaysSilent()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "noop-clear", "Noop clear");
        await _client.PutAsJsonAsync(FeatureUrl(project.Id, "noop-clear"), new
        {
            SetEstimate = true,
            EstimateHours = 8,
            EstimatedBy = "first-author",
        });

        var again = await _client.PutAsJsonAsync(FeatureUrl(project.Id, "noop-clear"), new
        {
            SetEstimate = true,
            EstimateHours = 8,
            EstimatedBy = "second-author",
        });
        again.StatusCode.ShouldBe(HttpStatusCode.OK);

        var read = await GetJsonAsync(FeatureUrl(project.Id, "noop-clear"));
        var body = read["body"]!.GetValue<string>();
        body.ShouldContain("estimate set: 8h by first-author");
        body.ShouldNotContain("second-author");
        read["estimatedBy"]!.GetValue<string>().ShouldBe("first-author");

        // A no-op clear on an already-unestimated row must not fabricate a log line either.
        var plain = await CreateProjectAsync();
        await CreateFeatureAsync(plain.Id, "never-estimated", "Never estimated");
        await _client.PutAsJsonAsync(FeatureUrl(plain.Id, "never-estimated"), new
        {
            SetEstimate = true,
            EstimateSize = (string?)null,
            EstimatedBy = "curious-pass",
        });
        var plainRead = await GetJsonAsync(FeatureUrl(plain.Id, "never-estimated"));
        plainRead["body"]!.GetValue<string>().ShouldNotContain("curious-pass");
        plainRead["estimatedBy"].ShouldBeNull();
    }

    [Fact]
    public async Task TaskUpsert_Estimate_RoundTripsThroughArtifactAndFeatureLog()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "task-est", "Task estimate");

        var create = await _client.PostAsJsonAsync($"/api/projects/{project.Id}/planning/features/task-est/artifacts", new
        {
            Kind = "task",
            Body = "<goal>Ship it.</goal>",
            Order = 0,
            SetEstimate = true,
            EstimateSize = "M",
            EstimateBucket = "ui-custom",
        });

        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var artifact = JsonNode.Parse(await create.Content.ReadAsStringAsync())!;
        artifact["estimateSize"]!.GetValue<string>().ShouldBe("M");
        artifact["estimateBand"]!["min"]!.GetValue<double>().ShouldBe(32);
        artifact["version"]!.GetValue<int>().ShouldBe(1);

        var feature = await GetJsonAsync(FeatureUrl(project.Id, "task-est"));
        feature["body"]!.GetValue<string>().ShouldContain("estimate set: M · ui-custom by ui");

        // The estimate lives on the artifact row, not in the feature-level estimate.
        feature["estimateSize"].ShouldBeNull();

        var read = await GetJsonAsync($"/api/planning/artifacts/{artifact["id"]!.GetValue<Guid>()}");
        read["estimateBucket"]!.GetValue<string>().ShouldBe("ui-custom");
    }

    [Fact]
    public async Task EstimateOnSpecKind_400NamesFeatureInstead()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "spec-est", "Spec estimate");

        var response = await _client.PostAsJsonAsync($"/api/projects/{project.Id}/planning/features/spec-est/artifacts", new
        {
            Kind = "spec",
            Body = "<goal>Docs.</goal>",
            SetEstimate = true,
            EstimateSize = "S",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("kind 'spec' cannot hold one");
    }

    [Fact]
    public async Task EstimateWrite_NeverTouchesValidatedSpecOrTaskBody()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "frozen", "Frozen");

        var spec = await _client.PostAsJsonAsync($"/api/projects/{project.Id}/planning/features/frozen/artifacts", new
        {
            Kind = "spec",
            Body = "<goal>Immutable.</goal>",
        });
        var specId = JsonNode.Parse(await spec.Content.ReadAsStringAsync())!["id"]!.GetValue<Guid>();
        (await _client.PostAsync($"/api/planning/artifacts/{specId}/validate", null))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var task = await _client.PostAsJsonAsync($"/api/projects/{project.Id}/planning/features/frozen/artifacts", new
        {
            Kind = "task",
            Body = "<goal>Work.</goal>",
            Order = 0,
        });
        var taskJson = JsonNode.Parse(await task.Content.ReadAsStringAsync())!;
        var taskId = taskJson["id"]!.GetValue<Guid>();
        var taskVersion = taskJson["version"]!.GetValue<int>();

        var written = await _client.PutAsJsonAsync($"/api/planning/artifacts/{taskId}", new
        {
            Body = "<goal>Work.</goal>",
            SetEstimate = true,
            EstimateHours = 4,
        });
        written.StatusCode.ShouldBe(HttpStatusCode.OK);
        var echo = JsonNode.Parse(await written.Content.ReadAsStringAsync())!;
        echo["estimateHours"]!.GetValue<double>().ShouldBe(4);
        echo["version"]!.GetValue<int>().ShouldBe(taskVersion);
        echo["status"]!.GetValue<string>().ShouldBe("todo");

        var feature = await GetJsonAsync(FeatureUrl(project.Id, "frozen"));
        var specRow = feature["artifacts"]!.AsArray().Single(a => a["kind"]!.GetValue<string>() == "spec");
        specRow["status"]!.GetValue<string>().ShouldBe("validated");
        specRow["version"]!.GetValue<int>().ShouldBe(1);
    }

    [Fact]
    public async Task Transitions_LeaveEstimatesUntouched_AndNeverDemandThem()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "transitions", "Transitions");

        // Nothing on any door may 409 because an estimate is missing.
        (await _client.PutAsJsonAsync(FeatureUrl(project.Id, "transitions"), new { Body = "<goal>Body.</goal>" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var task = await _client.PostAsJsonAsync($"/api/projects/{project.Id}/planning/features/transitions/artifacts", new
        {
            Kind = "task",
            Body = "<goal>Move me.</goal>\n\n<acceptance-criteria>\n- [ ] done-thing\n</acceptance-criteria>",
            Order = 0,
            SetEstimate = true,
            EstimateSize = "S",
            EstimateBucket = "crud",
        });
        var taskJson = JsonNode.Parse(await task.Content.ReadAsStringAsync())!;
        var taskId = taskJson["id"]!.GetValue<Guid>();

        (await _client.PostAsJsonAsync($"/api/planning/artifacts/{taskId}/status",
            new { Status = "review", LogNote = "handoff" })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.PostAsJsonAsync($"/api/planning/artifacts/{taskId}/log",
            new { Note = "transition pass" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var after = await GetJsonAsync($"/api/planning/artifacts/{taskId}");
        after["estimateSize"]!.GetValue<string>().ShouldBe("S");
        after["estimateBucket"]!.GetValue<string>().ShouldBe("crud");
        after["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("bucketCell");

        // Transitions do not re-stamp the estimate columns either.
        after["estimatedAt"]!.GetValue<string>().ShouldBe(taskJson["estimatedAt"]!.GetValue<string>());
        after["version"]!.GetValue<int>().ShouldBeGreaterThan(taskJson["version"]!.GetValue<int>());

        // ...and no transition endpoint wrote an estimate line into the feature log.
        var feature = await GetJsonAsync(FeatureUrl(project.Id, "transitions"));
        var log = feature["body"]!.GetValue<string>();
        CountOf(log, "estimate set:").ShouldBe(1);
    }

    [Fact]
    public async Task BoardAndQueue_CarryEstimateKeys_UnestimatedRowsStayByteOld()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "plain", "Plain row");
        await CreateFeatureAsync(project.Id, "estimated", "Estimated row");
        await _client.PutAsJsonAsync(FeatureUrl(project.Id, "estimated"), new
        {
            SetEstimate = true,
            EstimateHours = 12,
        });

        var board = JsonNode.Parse(await _client.GetStringAsync($"/api/projects/{project.Id}/planning/features"))!;
        var estimated = board.AsArray().Single(r => r["slug"]!.GetValue<string>() == "estimated");
        estimated["estimateHours"]!.GetValue<double>().ShouldBe(12);
        estimated["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("hours");
        var plain = board.AsArray().Single(r => r["slug"]!.GetValue<string>() == "plain")!.AsObject();
        plain.Select(p => p.Key).ShouldNotContain("estimateHours");
        plain.Select(p => p.Key).ShouldNotContain("estimateBand");

        var queue = JsonNode.Parse(
            await _client.GetStringAsync($"/api/agent/projects/{project.Id}/planning/task-queue"))!;
        var queueEstimated = queue["items"]!.AsArray()
            .Single(r => r["slug"]!.GetValue<string>() == "estimated");
        queueEstimated["estimateHours"]!.GetValue<double>().ShouldBe(12);
        var queuePlain = queue["items"]!.AsArray()
            .Single(r => r["slug"]!.GetValue<string>() == "plain")!.AsObject();
        queuePlain.Select(p => p.Key).ShouldNotContain("estimateBand");

        // Roster half of the feature read carries them too.
        var roster = await GetJsonAsync(FeatureUrl(project.Id, "estimated") + "?includeArtifacts=false");
        roster["estimateHours"]!.GetValue<double>().ShouldBe(12);
    }

    [Fact]
    public async Task UnestimatedBoardRow_HoldsExactlyThePre275KeyList()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "old-shape", "Old shape");

        var board = JsonNode.Parse(await _client.GetStringAsync($"/api/projects/{project.Id}/planning/features"))!;
        var row = board.AsArray().Single(r => r["slug"]!.GetValue<string>() == "old-shape")!.AsObject();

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
    public async Task EstimateSizesSettings_GetDefaults_PutMovesTheProjectedBand()
    {
        var defaults = JsonNode.Parse(await _client.GetStringAsync("/api/settings/estimate-sizes"))!;
        defaults["sizes"]!["XS"]!["typical"]!.GetValue<double>().ShouldBe(4);
        defaults["sizes"]!["M"]!["typical"]!.GetValue<double>().ShouldBe(16);
        defaults["buckets"]!["ui-custom"]!["XS"]!.GetValue<double>().ShouldBe(8);
        defaults["buckets"]!["ui-custom"]!["M"]!.GetValue<double>().ShouldBe(32);

        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "live-table", "Live table");
        await _client.PutAsJsonAsync(FeatureUrl(project.Id, "live-table"), new
        {
            SetEstimate = true,
            EstimateSize = "M",
            EstimateBucket = "ui-custom",
        });

        var put = await _client.PutAsJsonAsync("/api/settings/estimate-sizes", new
        {
            Sizes = new Dictionary<string, object>
            {
                ["XS"] = new { min = 2.0, typical = 4.0, max = 12.0 },
                ["S"] = new { min = 4.0, typical = 8.0, max = 24.0 },
                ["M"] = new { min = 8.0, typical = 24.0, max = 48.0 },
                ["L"] = new { min = 16.0, typical = 32.0, max = 96.0 },
                ["XL"] = new { min = 32.0, typical = 64.0, max = 160.0 },
            },
            Buckets = new Dictionary<string, object>
            {
                ["ui-custom"] = new Dictionary<string, double> { ["M"] = 66.0 },
            },
        });
        put.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonNode.Parse(await put.Content.ReadAsStringAsync())!["buckets"]!["ui-custom"]!["M"]!
            .GetValue<double>().ShouldBe(66);

        var after = await GetJsonAsync(FeatureUrl(project.Id, "live-table"));
        after["estimateBand"]!["min"]!.GetValue<double>().ShouldBe(66);
        after["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("bucketCell");

        // Size-only rows fall to the re-cut band: the L row keeps its own bucket cell gone from
        // the new table, so its basis moves to sizeTable.
        await CreateFeatureAsync(project.Id, "size-only", "Size only");
        await _client.PutAsJsonAsync(FeatureUrl(project.Id, "size-only"), new
        {
            SetEstimate = true,
            EstimateSize = "M",
        });
        var sizeOnly = await GetJsonAsync(FeatureUrl(project.Id, "size-only"));
        sizeOnly["estimateBand"]!["typical"]!.GetValue<double>().ShouldBe(24);
        sizeOnly["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("sizeTable");
    }

    [Fact]
    public async Task EstimateSizesSettings_TypicalAboveMax_ReturnsFieldError()
    {
        var response = await _client.PutAsJsonAsync("/api/settings/estimate-sizes", new
        {
            Sizes = new Dictionary<string, object>
            {
                ["XS"] = new { min = 2.0, typical = 4.0, max = 12.0 },
                ["S"] = new { min = 4.0, typical = 8.0, max = 24.0 },
                ["M"] = new { min = 40.0, typical = 16.0, max = 48.0 },
                ["L"] = new { min = 16.0, typical = 32.0, max = 96.0 },
                ["XL"] = new { min = 32.0, typical = 64.0, max = 160.0 },
            },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        problem["errors"]!.AsObject().TryGetPropertyValue("Sizes", out var errors).ShouldBeTrue();
        errors!.AsArray()[0]!.GetValue<string>().ShouldContain("typical");
    }

    [Fact]
    public async Task EstimateSizesSettings_UnknownBucketNames_400OnBucketsField()
    {
        var response = await _client.PutAsJsonAsync("/api/settings/estimate-sizes", new
        {
            Sizes = new Dictionary<string, object>
            {
                ["XS"] = new { min = 2.0, typical = 4.0, max = 12.0 },
                ["S"] = new { min = 4.0, typical = 8.0, max = 24.0 },
                ["M"] = new { min = 8.0, typical = 16.0, max = 48.0 },
                ["L"] = new { min = 16.0, typical = 32.0, max = 96.0 },
                ["XL"] = new { min = 32.0, typical = 64.0, max = 160.0 },
            },
            Buckets = new Dictionary<string, object>
            {
                ["backyard"] = new Dictionary<string, double> { ["S"] = 6.0 },
            },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonNode.Parse(await response.Content.ReadAsStringAsync())!["errors"]!
            .AsObject().TryGetPropertyValue("Buckets", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task AgentUpdateDoor_EstimateWrite_EchoesBandAndAttributesSessionlessAlias()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "agent-est", "Agent estimate");

        _client.DefaultRequestHeaders.Add("X-Overmind-Session", Guid.NewGuid().ToString());
        try
        {
            var response = await _client.PostAsJsonAsync(
                $"/api/agent/projects/{project.Id}/planning/features/agent-est/update", new
                {
                    LogNote = "estimate pass",
                    SetEstimate = true,
                    EstimateHours = 6,
                    EstimateSize = "S",
                });

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            var echo = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
            echo["estimateHours"]!.GetValue<double>().ShouldBe(6);
            echo["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("hours");
            echo["estimatedBy"]!.GetValue<string>().ShouldBe("agent");
        }
        finally
        {
            _client.DefaultRequestHeaders.Remove("X-Overmind-Session");
        }
    }

    [Fact]
    public async Task ClaimSettings_EstimateDisplay_DefaultsPersistsAndRejectsUnknown()
    {
        var project = await CreateProjectAsync();

        var fresh = await GetJsonAsync($"/api/projects/{project.Id}/claim-settings");
        fresh["estimateDisplay"]!.GetValue<string>().ShouldBe("both");

        var projectEcho = await GetJsonAsync($"/api/projects/{project.Id}");
        projectEcho["estimateDisplay"]!.GetValue<string>().ShouldBe("both");

        var put = await _client.PutAsJsonAsync($"/api/projects/{project.Id}/claim-settings", new
        {
            ClaimStaleThresholdMinutes = 15,
            AgentNamingRules = (string?)null,
            EstimateDisplay = "tshirt",
        });
        put.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonNode.Parse(await put.Content.ReadAsStringAsync())!["estimateDisplay"]!
            .GetValue<string>().ShouldBe("tshirt");

        var stored = await GetJsonAsync($"/api/projects/{project.Id}/claim-settings");
        stored["estimateDisplay"]!.GetValue<string>().ShouldBe("tshirt");
        var projectRow = await GetJsonAsync($"/api/projects/{project.Id}");
        projectRow["estimateDisplay"]!.GetValue<string>().ShouldBe("tshirt");

        var bad = await _client.PutAsJsonAsync($"/api/projects/{project.Id}/claim-settings", new
        {
            ClaimStaleThresholdMinutes = 15,
            AgentNamingRules = (string?)null,
            EstimateDisplay = "pixels",
        });
        bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await bad.Content.ReadAsStringAsync()).ShouldContain("none, hours, tshirt, both");
    }

    [Fact]
    public async Task TasksBatch_Estimate_RoundTripsPerRowAndLogsOnce()
    {
        var project = await CreateProjectAsync();
        await CreateFeatureAsync(project.Id, "batch-est", "Batch estimate");

        var response = await _client.PostAsJsonAsync(
            $"/api/agent/projects/{project.Id}/planning/features/batch-est/artifacts/tasks", new
            {
                Tasks = new object[]
                {
                    new
                    {
                        Body = "<goal>First.</goal>",
                        Order = 0,
                        SetEstimate = true,
                        EstimateSize = "M",
                        EstimateBucket = "ui-custom",
                        EstimatedBy = "mot",
                    },
                    new { Body = "<goal>Second.</goal>", Order = 1 },
                },
            });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rows = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["artifacts"]!.AsArray();

        var first = rows.Single(r => r["order"]!.GetValue<int>() == 0);
        first["estimateSize"]!.GetValue<string>().ShouldBe("M");
        first["estimateBucket"]!.GetValue<string>().ShouldBe("ui-custom");
        first["estimatedBy"]!.GetValue<string>().ShouldBe("mot");
        first["estimateBand"]!["min"]!.GetValue<double>().ShouldBe(32);
        first["estimateBand"]!["basis"]!.GetValue<string>().ShouldBe("bucketCell");

        var second = rows.Single(r => r["order"]!.GetValue<int>() == 1)!.AsObject();
        second.Select(p => p.Key).ShouldNotContain("estimateBand");

        var feature = await GetJsonAsync(FeatureUrl(project.Id, "batch-est"));
        CountOf(feature["body"]!.GetValue<string>(), "estimate set: M · ui-custom by mot").ShouldBe(1);
    }

    private static int CountOf(string haystack, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }

    private async Task<JsonNode> GetJsonAsync(string url) =>
        JsonNode.Parse(await _client.GetStringAsync(url))!;

    private static string FeatureUrl(Guid projectId, string slug) =>
        $"/api/projects/{projectId}/planning/features/{slug}";

    private async Task CreateFeatureAsync(Guid projectId, string slug, string title)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/projects/{projectId}/planning/features",
            new { Slug = slug, Title = title });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private async Task<CreatedProject> CreateProjectAsync()
    {
        var name = $"estimate-{Guid.NewGuid():N}";
        var response = await _client.PostAsJsonAsync("/api/projects", new
        {
            Name = name,
            DiskPath = TestPaths.DiskPath(name),
            Description = (string?)null,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var project = await response.Content.ReadFromJsonAsync<CreatedProject>(JsonOptions);
        return project!;
    }

    private sealed record CreatedProject(Guid Id, string Name, string EstimateDisplay);
}

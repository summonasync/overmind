using System.Net;
using Overmind.Host;
using Shouldly;
using Xunit;

namespace Overmind.Api.Tests;

public class PlanningCliEstimateTests
{
    private const string ProjectId = "ff313f29-8144-488c-94e6-5ea5dde57bfd";
    private const string SessionId = "6b8a2f1e-1c4d-4e5f-9a0b-1234567890ab";
    private const string Slug = "275-feature-estimates";
    private const string ArtifactId = "8cd89e86-b88c-4e1f-b38d-f40007f493de";

    private static readonly string UpdatePath = $"/api/agent/projects/{ProjectId}/planning/features/{Slug}/update";

    private static readonly string ArtifactsPath = $"/api/agent/projects/{ProjectId}/planning/features/{Slug}/artifacts";

    private static readonly string ArtifactReadPath = $"/api/agent/planning/artifacts/{ArtifactId}";

    private static readonly string RosterPath = $"/api/agent/projects/{ProjectId}/planning/features/{Slug}/artifacts";

    private const string StoredBody = "<goal>Estimate doors.</goal> <scope>feature 275 T3</scope>";

    [Fact]
    public async Task FeatureEstimate_SendsTheFlagWithEveryMemberAndDefaultsTheLogNote()
    {
        var stub = Stub(UpdatePath, FeatureEcho);
        var (output, _, code, _) = await RunAsync(
            ["planning", "feature", "estimate", Slug, "--hours", "16", "--size", "M", "--project", ProjectId],
            stub,
            Options());

        code.ShouldBe(0);
        var body = stub.BodyOf(r => r.Path == UpdatePath);
        body.ShouldNotBeNull();
        body.ShouldContain("\"setEstimate\":true");
        body.ShouldContain("\"estimateHours\":16");
        body.ShouldContain("\"estimateSize\":\"M\"");
        body.ShouldContain("\"estimateBucket\":null");
        body.ShouldContain("\"logNote\":\"estimate set\"");

        output.ShouldContain("estimate 16h · L · ui-std");
        output.ShouldContain("band 16-96h typical 32h · basis sizetable");
        output.ShouldContain("estimated by billy");
    }

    [Fact]
    public async Task FeatureEstimate_XsSize_SendsThroughAndRendersTheXsBand()
    {
        var stub = Stub(UpdatePath, """
            {"slug":"275-feature-estimates","status":"inProgress","version":13,"estimateSize":"XS",
             "estimateBand":{"min":2,"max":12,"typical":4,"basis":"sizeTable"}}
            """);
        var (output, _, code, _) = await RunAsync(
            ["planning", "feature", "estimate", Slug, "--size", "XS", "--project", ProjectId],
            stub,
            Options());

        code.ShouldBe(0);
        stub.BodyOf(r => r.Path == UpdatePath).ShouldContain("\"estimateSize\":\"XS\"");
        output.ShouldContain("XS");
        output.ShouldContain("band 2-12h typical 4h");
    }

    [Fact]
    public async Task FeatureEstimate_ClearFlag_NullsTheTripleAndSaysCleared()
    {
        var stub = Stub(UpdatePath, """{"slug":"275-feature-estimates","status":"inProgress","version":12}""");
        var (output, _, code, _) = await RunAsync(
            ["planning", "feature", "estimate", Slug, "--clear", "--project", ProjectId], stub, Options());

        code.ShouldBe(0);
        var body = stub.BodyOf(r => r.Path == UpdatePath);
        body.ShouldContain("\"setEstimate\":true");
        foreach (var member in new[] { "estimateHours", "estimateSize", "estimateBucket" })
        {
            body.ShouldContain($@"""{member}""");
            body.ShouldNotContain($@"""{member}"":16");
        }

        body.ShouldContain("\"logNote\":\"estimate cleared\"");
        output.ShouldContain("estimate no estimate");
    }

    [Fact]
    public async Task FeatureEstimate_JsonFlag_PrintsTheHostBodyVerbatim()
    {
        var stub = Stub(UpdatePath, FeatureEcho);
        var (output, _, code, _) = await RunAsync(
            ["planning", "feature", "estimate", Slug, "--size", "L", "--json", "--project", ProjectId],
            stub,
            Options());

        code.ShouldBe(0);
        output.ShouldBe(FeatureEcho + Environment.NewLine);
        output.ShouldContain("\"estimateSize\":\"L\"");

        var plain = await RunAsync(
            ["planning", "feature", "estimate", Slug, "--size", "L", "--project", ProjectId], stub, Options());
        plain.Output.ShouldContain("estimate 16h · L · ui-std");
    }

    [Fact]
    public async Task TaskEstimate_ByAlias_ReadsTheRowAndWritesThroughTheFeatureDoor()
    {
        var stub = Stub(UpdatePath, FeatureEcho)
            .On("GET", RosterPath, $$"""{"artifacts":[{"artifactId":"{{ArtifactId}}","kind":"task","order":4}]}""")
            .On("GET", ArtifactReadPath, $$"""
                {"id":"{{ArtifactId}}","kind":"task","status":"todo","version":2,"order":4,
                 "body":"<goal>Estimate doors.</goal> <scope>feature 275 T3</scope>"}
                """)
            .On("POST", ArtifactsPath, TaskEcho);

        var (output, _, code, _) = await RunAsync(
            ["planning", "task", "estimate", $"{Slug}/T4", "--size", "S", "--project", ProjectId],
            stub,
            Options());

        code.ShouldBe(0);
        var body = stub.BodyOf(r => r.Method == "POST" && r.Path == ArtifactsPath);
        body.ShouldContain("\"body\":\"" + StoredBody + "\"");
        body.ShouldContain("\"kind\":\"task\"");
        body.ShouldContain("\"order\":4");
        body.ShouldContain("\"source\":\"agent\"");
        body.ShouldContain("\"setEstimate\":true");
        body.ShouldContain("\"estimateSize\":\"S\"");
        body.ShouldContain("\"estimateHours\":null");
        body.ShouldNotContain("logNote");

        output.ShouldContain("275-feature-estimates/task #04 · task");
        output.ShouldContain("estimate S · ui-std");
        output.ShouldContain("[review] v7");
    }

    [Fact]
    public async Task TaskEstimate_LogNoteIsRefusedNotIgnored()
    {
        var stub = new StubOvermindApi()
            .On("GET", RosterPath, $$"""{"artifacts":[{"artifactId":"{{ArtifactId}}","kind":"task","order":4}]}""");
        var (_, error, code, _) = await RunAsync(
            [
                "planning", "task", "estimate", $"{Slug}/T4",
                "--size", "S", "--log-note", "a why with no home here", "--project", ProjectId,
            ],
            stub,
            Options());

        code.ShouldBe(2);
        error.ShouldContain("--log-note belongs to feature estimate");
        stub.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task TaskEstimate_ByGuidNeedsTheFeatureSlug()
    {
        var stub = new StubOvermindApi();
        var (_, error, code, _) = await RunAsync(
            ["planning", "task", "estimate", ArtifactId, "--clear", "--project", ProjectId], stub, Options());

        code.ShouldBe(2);
        error.ShouldContain("--feature");
        stub.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("--clear", "--hours", "16", "clear nulls the whole triple")]
    [InlineData("--json", null, null, "carries --hours, --size or --bucket, or --clear")]
    public async Task Estimate_WriteShapeViolations_StopBeforeTheHost(
        string first, string? second, string? third, string expectedText)
    {
        var stub = new StubOvermindApi();
        var args = new List<string> { "planning", "feature", "estimate", Slug, first };
        if (second is not null)
        {
            args.Add(second);
        }

        if (third is not null)
        {
            args.Add(third);
        }

        args.Add("--project");
        args.Add(ProjectId);

        var (_, error, code, _) = await RunAsync([.. args], stub, Options());

        code.ShouldBe(2);
        error.ShouldContain(expectedText);
        stub.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task FeatureEstimate_NonNumericHours_IsAUsageError()
    {
        var stub = new StubOvermindApi();
        var (_, error, code, _) = await RunAsync(
            ["planning", "feature", "estimate", Slug, "--hours", "two", "--project", ProjectId], stub, Options());

        code.ShouldBe(2);
        error.ShouldContain("--hours expects a number");
        stub.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Estimate_ClaimLockConflict_PrintsTheHolderAndExitsOne()
    {
        var stub = Stub(UpdatePath,
            """{"detail":"Feature '275-feature-estimates': claim held by Rex by claude (alive)."}""",
            HttpStatusCode.Conflict);
        var (output, error, code, _) = await RunAsync(
            ["planning", "feature", "estimate", Slug, "--size", "M", "--project", ProjectId], stub, Options());

        code.ShouldBe(1);
        output.ShouldBeEmpty();
        error.ShouldContain("claim held by Rex by claude");
    }

    [Fact]
    public async Task Estimate_WriteCarriesTheCallerSessionHeader()
    {
        var stub = Stub(UpdatePath, FeatureEcho);
        var (_, _, code, _) = await RunAsync(
            ["planning", "feature", "estimate", Slug, "--size", "M", "--project", ProjectId], stub, Options());

        code.ShouldBe(0);
        stub.Requests.Single(r => r.Path == UpdatePath).SessionHeader.ShouldBe(SessionId);
    }

    private const string FeatureEcho =
        """
        {"slug":"275-feature-estimates","status":"inProgress","version":11,
         "estimateHours":16,"estimateSize":"L","estimateBucket":"ui-std",
         "estimatedAt":"2026-11-30T09:00:00Z","estimatedBy":"billy",
         "estimateBand":{"min":16,"max":96,"typical":32,"basis":"SizeTable"}}
        """;

    private const string TaskEcho =
        """
        {"id":"8cd89e86-b88c-4e1f-b38d-f40007f493de","kind":"task","status":"review","version":7,"order":4,
         "estimateSize":"S","estimateBucket":"ui-std","estimatedBy":"billy",
         "estimateBand":{"min":4,"max":24,"typical":8,"basis":"SizeTable"}}
        """;

    private static StubOvermindApi Stub(string path, string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new StubOvermindApi().On("POST", path, json, status);

    private static PlanningCliOptions Options() => new(SessionId, "billy", "claude");

    private static async Task<(string Output, string Error, int Code, StubOvermindApi Stub)> RunAsync(
        string[] args, StubOvermindApi stub, PlanningCliOptions? options = null)
    {
        using var http = new HttpClient(stub) { BaseAddress = new Uri("http://127.0.0.1:4761") };
        var client = new PlanningCliClient(http, "http://127.0.0.1:4761");
        var output = new StringWriter();
        var error = new StringWriter();
        var code = await PlanningCli.ExecuteAsync(
            args,
            client,
            options ?? new PlanningCliOptions(null, "agent", "unknown"),
            output,
            error,
            CancellationToken.None);
        return (output.ToString(), error.ToString(), code, stub);
    }
}

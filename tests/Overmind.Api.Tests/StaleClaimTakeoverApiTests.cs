using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Overmind.Core;
using Overmind.Host.Api;
using Shouldly;
using Xunit;

namespace Overmind.Api.Tests;

// Dead-holder staleness and the take-over door (owner rulings 2026-11-29, issues 02f6678c + 713bd11e).
public sealed class StaleClaimTakeoverApiTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ApiFactory _factory;
    private readonly HttpClient _client;
    private readonly SqliteConnection _db;
    private readonly string _diskPath;

    public StaleClaimTakeoverApiTests()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"overmind-takeover-{Guid.NewGuid():N}.db");
        _factory = new ApiFactory(databasePath);
        _client = _factory.CreateClient();
        _db = new SqliteConnection($"Data Source={databasePath};Pooling=false");
        _db.Open();
        _diskPath = TestPaths.DiskPath($"takeover-{Guid.NewGuid():N}");
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _db.Dispose();
    }

    [Fact]
    public async Task Claim_DeadFingerprintHolder_TakesOverDespiteFreshHeartbeat()
    {
        var projectId = await CreateProjectAsync();
        var dead = await SeedSessionAsync("obiwan", "claude", TimeSpan.Zero, fingerprint: DeadFingerprint());
        await SeedClaimAsync(projectId, "001-take-me", dead, "obiwan", "claude");
        var caller = await SeedSessionAsync("han-solo", "claude", TimeSpan.Zero);

        var response = await ClaimAsync(projectId, "001-take-me", caller, "han-solo", "claude");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadFeatureText(projectId, "001-take-me", "ClaimedByAlias")).ShouldBe("han-solo");
        (await ReadFeatureText(projectId, "001-take-me", "ClaimSessionId")).ShouldBe(Text(caller));
        (await ReadFeatureText(projectId, "001-take-me", "Body"))
            .ShouldContain("took over stale claim of obiwan by claude");
        await ScalarText($"SELECT HolderDeadAt FROM AgentSessions WHERE Id = '{Text(dead)}'")
            .ShouldNotBeNull();
    }

    [Fact]
    public async Task Claim_OrphanHolderRowMissing_TakesOverWithout500()
    {
        // The 713bd11e shape: the holder row is gone from the registry entirely.
        var projectId = await CreateProjectAsync();
        var orphan = await SeedSessionAsync("obiwan", "claude", TimeSpan.Zero, fingerprint: DeadFingerprint());
        await SeedClaimAsync(projectId, "002-orphan", orphan, "obiwan", "claude");
        await ExecuteAsync($"DELETE FROM AgentSessions WHERE Id = '{Text(orphan)}'");
        var caller = await SeedSessionAsync("han-solo", "claude", TimeSpan.Zero);

        var response = await ClaimAsync(projectId, "002-orphan", caller, "han-solo", "claude");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadFeatureText(projectId, "002-orphan", "ClaimedByAlias")).ShouldBe("han-solo");
        (await ScalarText($"SELECT COUNT(*) FROM FeatureClaimSpans " +
            $"WHERE FeatureId = '{Text(await FeatureIdAsync(projectId, "002-orphan"))}' AND ReleasedAt IS NULL"))
            .ShouldBe("1");
    }

    [Fact]
    public async Task Claim_EndedHolderRow_StillTakeOverableByAnyAgent()
    {
        var projectId = await CreateProjectAsync();
        var ended = await SeedSessionAsync(
            "obiwan", "claude", TimeSpan.FromMinutes(40), endedAgo: TimeSpan.FromMinutes(10));
        await SeedClaimAsync(projectId, "003-ended", ended, "obiwan", "claude");
        var caller = await SeedSessionAsync("chewbacca", "claude", TimeSpan.Zero);

        var response = await ClaimAsync(projectId, "003-ended", caller, "chewbacca", "claude");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadFeatureText(projectId, "003-ended", "ClaimedByAlias")).ShouldBe("chewbacca");
    }

    [Fact]
    public async Task Claim_LiveFingerprintHolder_Still409sNamingTheHolder()
    {
        var projectId = await CreateProjectAsync();
        var alive = await SeedSessionAsync(
            "obiwan", "claude", TimeSpan.Zero, fingerprint: SelfFingerprint());
        await SeedClaimAsync(projectId, "004-alive", alive, "obiwan", "claude");
        var caller = await SeedSessionAsync("han-solo", "claude", TimeSpan.Zero);

        var response = await ClaimAsync(projectId, "004-alive", caller, "han-solo", "claude");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var detail = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["detail"]!
            .GetValue<string>();
        detail.ShouldContain("obiwan");
        detail.ShouldContain("alive");
        (await ReadFeatureText(projectId, "004-alive", "ClaimedByAlias")).ShouldBe("obiwan");
    }

    [Fact]
    public async Task FeatureDetail_DeadHolderClaimProjectsStale()
    {
        var projectId = await CreateProjectAsync();
        var dead = await SeedSessionAsync("obiwan", "claude", TimeSpan.Zero, fingerprint: DeadFingerprint());
        await SeedClaimAsync(projectId, "005-projection", dead, "obiwan", "claude");

        var response = await _client.GetAsync(
            $"/api/projects/{projectId}/planning/features/005-projection");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        body.GetProperty("claimState").GetString().ShouldBe("stale");
    }

    [Fact]
    public async Task Unclaim_ForeignCallerAgainstDeadHolder_StillRefused()
    {
        var projectId = await CreateProjectAsync();
        var dead = await SeedSessionAsync("obiwan", "claude", TimeSpan.Zero, fingerprint: DeadFingerprint());
        await SeedClaimAsync(projectId, "006-unclaim", dead, "obiwan", "claude");
        var caller = await SeedSessionAsync("han-solo", "claude", TimeSpan.Zero);

        using var message = new HttpRequestMessage(
            HttpMethod.Post, $"/api/agent/projects/{projectId}/planning/features/006-unclaim/unclaim")
        {
            Content = JsonContent.Create(new { }, options: JsonOptions),
        };
        message.Headers.Add(SessionHeader.Name, caller.ToString());
        var response = await _client.SendAsync(message);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadFeatureText(projectId, "006-unclaim", "ClaimedByAlias")).ShouldBe("obiwan");
    }

    [Fact]
    public async Task Register_DeadHolderFreesTheAliasForAnExplicitRegistration()
    {
        // A dead runtime's alias is not a live hold: the explicit-alias door must let the name go
        // the moment the probe proves the holder gone, heartbeat window or not.
        var projectId = await CreateProjectAsync();
        await SeedSessionAsync("obiwan", "claude", TimeSpan.Zero, fingerprint: DeadFingerprint());

        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/agent/sessions")
        {
            Content = JsonContent.Create(
                new { Alias = "obiwan", Vendor = "claude" }, options: JsonOptions),
        };
        var response = await _client.SendAsync(message);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task TouchKeepAlive_WithSessionHeader_DoesNotResurrectDeadHolder()
    {
        // The adapter stamps its session header on keep-alive posts too; if that path touched,
        // a stuck adapter child would revive its dead runtime's stamp every period — the exact
        // failure the Beat/Touch split exists to prevent (review F1).
        var projectId = await CreateProjectAsync();
        var dead = await SeedSessionAsync("obiwan", "claude", TimeSpan.Zero, fingerprint: DeadFingerprint());
        await SeedClaimAsync(projectId, "007-keepalive", dead, "obiwan", "claude");

        var detail = await _client.GetAsync($"/api/projects/{projectId}/planning/features/007-keepalive");
        detail.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ScalarText($"SELECT HolderDeadAt FROM AgentSessions WHERE Id = '{Text(dead)}'"))
            .ShouldNotBeNull();

        using var touch = new HttpRequestMessage(HttpMethod.Post, $"/api/agent/sessions/{dead}/touch");
        touch.Headers.Add(SessionHeader.Name, dead.ToString());
        var touchResponse = await _client.SendAsync(touch);

        touchResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ScalarText($"SELECT HolderDeadAt FROM AgentSessions WHERE Id = '{Text(dead)}'"))
            .ShouldNotBeNull();

        var caller = await SeedSessionAsync("han-solo", "claude", TimeSpan.Zero);
        var claim = await ClaimAsync(projectId, "007-keepalive", caller, "han-solo", "claude");
        claim.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static string DeadFingerprint() =>
        $"{AgentSession.MachineTag(Environment.MachineName)}:{int.MaxValue}:1764400000";

    private static string SelfFingerprint() =>
        $"{AgentSession.MachineTag(Environment.MachineName)}:{Environment.ProcessId}:" +
        $"{new DateTimeOffset(System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime()).ToUnixTimeSeconds()}";

    private async Task<HttpResponseMessage> ClaimAsync(
        Guid projectId, string slug, Guid sessionId, string alias, string vendor)
    {
        using var message = new HttpRequestMessage(
            HttpMethod.Post, $"/api/agent/projects/{projectId}/planning/features/{slug}/claim")
        {
            Content = JsonContent.Create(new { Alias = alias, Vendor = vendor }, options: JsonOptions),
        };
        message.Headers.Add(SessionHeader.Name, sessionId.ToString());
        return await _client.SendAsync(message);
    }

    private async Task<Guid> CreateProjectAsync()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/projects", new { Name = $"takeover-{Guid.NewGuid():N}", DiskPath = _diskPath, Description = (string?)null },
            JsonOptions);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var project = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        return project.GetProperty("id").GetGuid();
    }

    private async Task SeedClaimAsync(
        Guid projectId, string slug, Guid sessionId, string alias, string vendor)
    {
        var create = await _client.PostAsJsonAsync(
            $"/api/projects/{projectId}/planning/features",
            new { Slug = slug, Title = slug, Body = string.Empty },
            JsonOptions);
        create.StatusCode.ShouldBe(HttpStatusCode.Created);

        await ExecuteAsync($"""
            UPDATE PlanningFeatures
            SET ClaimedByAlias = '{alias}',
                ClaimedByVendor = '{vendor}',
                ClaimedAt = '{Now()}',
                ClaimSessionId = '{Text(sessionId)}'
            WHERE ProjectId = '{Text(projectId)}' AND Slug = '{slug}'
            """);
    }

    private async Task<Guid> SeedSessionAsync(
        string alias, string vendor, TimeSpan lastSeenAgo, string? fingerprint = null, TimeSpan? endedAgo = null)
    {
        var id = Guid.NewGuid();
        var startedAt = DateTime.UtcNow.AddMinutes(-30);
        await ExecuteAsync($"""
            INSERT INTO AgentSessions (Id, Alias, Vendor, StartedAt, LastSeenAt, EndedAt, ProcessFingerprint)
            VALUES ('{Text(id)}', '{alias}', '{vendor}', '{startedAt:yyyy-MM-dd HH:mm:ss}',
                    '{DateTime.UtcNow - lastSeenAgo:yyyy-MM-dd HH:mm:ss}', {FormatEnded(endedAgo)},
                    {(fingerprint is null ? "NULL" : $"'{fingerprint}'")})
            """);
        return id;
    }

    private static string FormatEnded(TimeSpan? ago) =>
        ago is null ? "NULL" : $"'{DateTime.UtcNow - ago:yyyy-MM-dd HH:mm:ss}'";

    private async Task<string> ReadFeatureText(Guid projectId, string slug, string column) =>
        (await ScalarText($"SELECT {column} FROM PlanningFeatures " +
            $"WHERE ProjectId = '{Text(projectId)}' AND Slug = '{slug}'"))!;

    private async Task<Guid> FeatureIdAsync(Guid projectId, string slug) =>
        Guid.Parse((await ReadFeatureText(projectId, slug, "Id"))!);

    private async Task<string?> ScalarText(string sql)
    {
        using var command = _db.CreateCommand();
        command.CommandText = sql;
        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? null : Convert.ToString(result);
    }

    private async Task ExecuteAsync(string sql)
    {
        using var command = _db.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static string Now() => Text(DateTime.UtcNow);

    private static string Text(Guid value) => value.ToString().ToUpperInvariant();

    private static string Text(DateTime value) => value.ToString("yyyy-MM-dd HH:mm:ss");
}

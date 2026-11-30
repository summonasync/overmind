using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Overmind.Host.Api;
using Shouldly;
using Xunit;

namespace Overmind.Api.Tests;

public sealed class EstimateClaimLockApiTests : IDisposable
{
    private const string HolderIdentity = "Rex by claude (alive)";

    private static readonly Guid HolderSession = Guid.NewGuid();
    private static readonly Guid ForeignSession = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ApiFactory _factory;
    private readonly HttpClient _client;
    private readonly SqliteConnection _db;

    public EstimateClaimLockApiTests()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"overmind-275-lock-{Guid.NewGuid():N}.db");
        _factory = new ApiFactory(databasePath);
        _client = _factory.CreateClient();
        _db = new SqliteConnection($"Data Source={databasePath};Pooling=false");
        _db.Open();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _db.Dispose();
    }

    [Fact]
    public async Task FeatureEstimate_ForeignSession409_HolderSessionWrites()
    {
        var project = await CreateProjectAsync();
        var slug = await ClaimedFeatureAsync(project.Id, "lock-feature");
        var url = $"/api/agent/projects/{project.Id}/planning/features/{slug}/update";

        var foreign = await PostAsync(url, ForeignSession,
            new { logNote = "probe", setEstimate = true, estimateSize = "M" });
        foreign.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await foreign.Content.ReadFromJsonAsync<ProblemJson>(JsonOptions);
        problem!.Title.ShouldBe("FeatureClaimHeld");
        problem.Detail!.ShouldContain($"claim held by {HolderIdentity}");

        var holder = await PostAsync(url, HolderSession,
            new { logNote = "planner estimate", setEstimate = true, estimateSize = "M", estimateHours = 16.0 });
        holder.StatusCode.ShouldBe(HttpStatusCode.OK);
        var echo = JsonDocument.Parse(await holder.Content.ReadAsStringAsync());
        echo.RootElement.GetProperty("estimateSize").GetString().ShouldBe("M");
        echo.RootElement.GetProperty("estimateHours").GetDouble().ShouldBe(16);
        echo.RootElement.GetProperty("estimatedBy").GetString().ShouldBe("Rex");
        echo.RootElement.GetProperty("estimateBand").GetProperty("typical").GetDouble().ShouldBe(16);
    }

    [Fact]
    public async Task TaskEstimate_ForeignSession409_HolderSessionWrites()
    {
        var project = await CreateProjectAsync();
        var slug = await ClaimedFeatureAsync(project.Id, "lock-task");
        var taskBody = $"# Task under lock\n\n<goal>Keep the claim honest.</goal>\n<acceptance-criteria>\n- [ ] proof\n</acceptance-criteria>\n";
        var url = $"/api/agent/projects/{project.Id}/planning/features/{slug}/artifacts";

        var seeded = await PostAsync(url, HolderSession,
            new { kind = "task", order = 7, body = taskBody }, HttpStatusCode.Created);
        var seededRow = JsonDocument.Parse(await seeded.Content.ReadAsStringAsync()).RootElement;
        var taskId = seededRow.GetProperty("id").GetGuid();
        var versionAfterCreate = seededRow.GetProperty("version").GetInt32();

        // The door the agent tools use: read the stored row, resend its body byte-for-byte. The
        // host canonicalizes XML sections on create, so the stored body — not the typed one — is
        // the identity the estimate write must preserve.
        var stored = await _client.GetAsync($"/api/agent/planning/artifacts/{taskId}");
        var storedBody = JsonDocument.Parse(await stored.Content.ReadAsStringAsync())
            .RootElement.GetProperty("body").GetString();
        storedBody.ShouldNotBeNull();

        var foreign = await PostAsync(url, ForeignSession,
            new { kind = "task", order = 7, body = storedBody, setEstimate = true, estimateSize = "L" });
        foreign.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await foreign.Content.ReadFromJsonAsync<ProblemJson>(JsonOptions);
        problem!.Title.ShouldBe("FeatureClaimHeld");

        var holder = await PostAsync(url, HolderSession,
            new { kind = "task", order = 7, body = storedBody, setEstimate = true, estimateBucket = "qa-auto" });
        // The door derives isNew from Version == 1 and an estimate write never bumps the version,
        // so a v1 task answers 201 — success is the contract here, the status code is not.
        holder.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
        var echo = JsonDocument.Parse(await holder.Content.ReadAsStringAsync());
        echo.RootElement.GetProperty("estimateBucket").GetString().ShouldBe("qa-auto");
        echo.RootElement.GetProperty("body").GetString().ShouldBe(storedBody);
        echo.RootElement.GetProperty("version").GetInt32().ShouldBe(versionAfterCreate);

        var feature = await _client.GetAsync(
            $"/api/agent/projects/{project.Id}/planning/features/{slug}?includeArtifacts=false");
        var featureBody = JsonDocument.Parse(await feature.Content.ReadAsStringAsync())
            .RootElement.GetProperty("body").GetString();
        featureBody.ShouldContain("estimate set: qa-auto by Rex");
    }

    private async Task<string> ClaimedFeatureAsync(Guid projectId, string suffix)
    {
        var slug = $"275-{suffix}";
        await PostAsync($"/api/agent/projects/{projectId}/planning/features", HolderSession,
            new { slug, title = $"Claim lock probe {suffix}", body = $"<goal>{suffix}</goal>" }, HttpStatusCode.Created);

        await InsertAsync($"""
            INSERT OR REPLACE INTO AgentSessions (Id, Alias, Vendor, StartedAt, LastSeenAt, EndedAt)
            VALUES ('{HolderSession.ToString().ToUpperInvariant()}', 'Rex', 'claude',
                    '{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}', '{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}', NULL)
            """);
        await InsertAsync($"""
            INSERT OR REPLACE INTO AgentSessions (Id, Alias, Vendor, StartedAt, LastSeenAt, EndedAt)
            VALUES ('{ForeignSession.ToString().ToUpperInvariant()}', 'Other', 'claude',
                    '{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}', '{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}', NULL)
            """);
        await InsertAsync($"""
            UPDATE PlanningFeatures
            SET ClaimedByAlias = 'Rex', ClaimedByVendor = 'claude',
                ClaimedAt = '{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}',
                ClaimSessionId = '{HolderSession.ToString().ToUpperInvariant()}'
            WHERE ProjectId = '{projectId.ToString().ToUpperInvariant()}' AND Slug = '{slug}'
            """);

        return slug;
    }

    private async Task<HttpResponseMessage> PostAsync(
        string url, Guid session, object body, HttpStatusCode expect = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add(SessionHeader.Name, session.ToString());
        request.Content = JsonContent.Create(body, options: JsonOptions);

        var response = await _client.SendAsync(request);
        if (expect != default)
        {
            response.StatusCode.ShouldBe(expect);
        }

        return response;
    }

    private async Task<ProjectJson> CreateProjectAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/projects",
            new { Name = $"275-lock-{Guid.NewGuid():N}", DiskPath = $"/tmp/275-lock-{Guid.NewGuid():N}", Description = "" },
            JsonOptions);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ProjectJson>(JsonOptions))!;
    }

    private async Task InsertAsync(string sql)
    {
        await using var command = _db.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private sealed record ProjectJson(Guid Id, string Name, string DiskPath, string Description);

    private sealed record ProblemJson(string? Title, int? Status, string? Detail);
}

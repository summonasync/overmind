using Microsoft.EntityFrameworkCore;
using Overmind.Core;
using Overmind.Core.Planning;
using Overmind.Host.Api.Mapping;
using Overmind.Infrastructure.Persistence;
using Overmind.Infrastructure.Planning;

namespace Overmind.Host.Api;

// One door-side shape for every estimate write: the setEstimate flag scopes the clear semantics
// (System.Text.Json cannot tell an absent key from an explicit null), and the author comes from
// the caller session when there is one — a stated name is a fallback for the human door, never
// an override of an identified agent.
internal static class PlanningEstimateDoor
{
    internal static async Task<EstimateWrite?> FromWireAsync(
        bool setEstimate,
        double? hours,
        string? size,
        string? bucket,
        string? statedBy,
        HttpRequest? http,
        OvermindDbContext? db,
        CancellationToken ct)
    {
        if (!setEstimate)
        {
            return null;
        }

        var hasSessionHeader = http is not null && SessionHeader.TryRead(http, out _);
        var alias = http is not null && db is not null
            ? await ResolveSessionAliasAsync(http, db, ct)
            : null;

        var author = alias ??
            (string.IsNullOrWhiteSpace(statedBy) ? null : statedBy.Trim()) ??
            (hasSessionHeader ? "agent" : "ui");

        return new EstimateWrite(hours, size, bucket, author);
    }

    internal static PlanningMapper.EstimateColumns EstimateColumns(
        PlanningFeature feature, EstimateSizeTable sizes) =>
        PlanningMapper.EstimateColumnsOf(
            feature.EstimateHours, feature.EstimateSize, feature.EstimateBucket,
            feature.EstimatedAt, feature.EstimatedBy, sizes);

    private static async Task<string?> ResolveSessionAliasAsync(
        HttpRequest http, OvermindDbContext db, CancellationToken ct)
    {
        if (!SessionHeader.TryRead(http, out var sessionId))
        {
            return null;
        }

        var alias = await db.AgentSessions
            .Where(s => s.Id == sessionId)
            .Select(s => s.Alias)
            .FirstOrDefaultAsync(ct);

        return string.IsNullOrWhiteSpace(alias) ? null : alias;
    }
}

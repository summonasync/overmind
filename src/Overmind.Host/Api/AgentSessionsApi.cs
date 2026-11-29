using Microsoft.EntityFrameworkCore;
using Overmind.Core;
using Overmind.Host.Api.Contracts;
using Overmind.Infrastructure.Persistence;
using Overmind.Infrastructure.Planning;

namespace Overmind.Host.Api;

public static class AgentSessionsApi
{
    public static RouteGroupBuilder MapAgentSessionsApi(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapAgentGroup();

        group.MapPost("/sessions", Register);
        group.MapPost("/sessions/{id:guid}/role", SetRole);
        group.MapPost("/sessions/{id:guid}/identity", SetIdentity);
        group.MapPost("/sessions/{id:guid}/end", End);
        group.MapPost("/sessions/{id:guid}/touch", Touch);

        return group;
    }

    private static async Task<IResult> Register(
        RegisterAgentSessionRequest request, OvermindDbContext db,
        HolderLivenessService liveness, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Alias) || string.IsNullOrWhiteSpace(request.Vendor))
        {
            return HttpErrors.BadRequest("Alias and vendor are required to register an agent session.");
        }

        var alias = request.Alias.Trim();
        string? fingerprint;
        try
        {
            fingerprint = AgentSession.NormalizeFingerprint(request.ProcessFingerprint);
        }
        catch (ArgumentException ex)
        {
            return HttpErrors.BadRequest(ex.Message);
        }

        if (fingerprint is not null && !AgentSession.TryParseFingerprint(fingerprint, out _, out _, out _))
        {
            return HttpErrors.BadRequest(
                "Process fingerprint must be '<machine-tag>:<pid>:<process-start-unix-seconds>'.");
        }

        // Registration liveness door (issue f0e4c26f): two adapters with an explicit OVERMIND_ALIAS
        // must not both read alive — the second registration names the holder instead of silently
        // coexisting. Stale or ended holders free the alias, the placeholder path never hits this.
        var aliveSince = await AliveSinceAsync(db, ct);
        await liveness.StampDeadHoldersAsync(DateTime.UtcNow, aliveSince, ct);
        if (!alias.Equals(AgentSession.PlaceholderAlias, StringComparison.Ordinal) &&
            await FindAliveAliasHolderAsync(db, Guid.Empty, alias, aliveSince, ct) is { } aliveHolder)
        {
            return HttpErrors.Conflict(AliasHeldDetail(alias, aliveHolder));
        }

        if (alias.Equals(AgentSession.PlaceholderAlias, StringComparison.Ordinal) &&
            request.PriorSessionId is { } priorId &&
            await db.AgentSessions.FirstOrDefaultAsync(s => s.Id == priorId, ct) is { } prior &&
            !prior.Alias.Equals(AgentSession.PlaceholderAlias, StringComparison.Ordinal))
        {
            // Reconnect re-attach, fingerprint-gated (issue 02f6678c): the workspace stamp alone
            // only proves "same repo", which collapsed parallel runtimes into one row. A stamped
            // row resumes for its own runtime (fingerprint match) or, on pre-fingerprint rows,
            // for the first fingerprinted caller which adopts it (bootstrap carve-out). A foreign
            // fingerprint never re-attaches: the caller mints its own row, and the dead holder's
            // claims stay take-over fuel (owner ruling 2026-11-29). Fingerprint-less callers keep
            // today's trust rule verbatim; the rival check rides the same conditional write as the
            // identity door, so a concurrent identity_set loses cleanly. Only the placeholder path
            // resumes; an explicit alias is the operator's choice and always mints fresh.
            var now = DateTime.UtcNow;
            var legacyRow = prior.ProcessFingerprint is null;
            var resumes = fingerprint is null || legacyRow || prior.MatchesFingerprint(fingerprint);

            if (resumes)
            {
                // The fingerprint read is pinned into the CAS: two first-adopters racing over a
                // legacy row must not both land — the loser falls through to a fresh mint (F2).
                var priorFp = prior.ProcessFingerprint;
                var update = await db.AgentSessions
                    .Where(s => s.Id == priorId &&
                                s.Alias == prior.Alias &&
                                (priorFp == null ? s.ProcessFingerprint == null
                                                 : s.ProcessFingerprint == priorFp) &&
                                !db.AgentSessions.Any(h =>
                                    h.Id != priorId &&
                                    h.Alias == prior.Alias &&
                                    h.EndedAt == null &&
                                    h.HolderDeadAt == null &&
                                    h.LastSeenAt >= aliveSince))
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(s => s.StartedAt, now)
                        .SetProperty(s => s.LastSeenAt, now)
                        .SetProperty(s => s.EndedAt, (DateTime?)null)
                        .SetProperty(s => s.ProcessFingerprint, fingerprint ?? prior.ProcessFingerprint)
                        .SetProperty(s => s.HolderDeadAt, fingerprint is null ? prior.HolderDeadAt : (DateTime?)null), ct);

                if (update == 1)
                {
                    await db.Entry(prior).ReloadAsync(ct);
                    return Results.Created($"/api/agent/sessions/{prior.Id}", ToResponse(prior));
                }
            }
        }

        AgentSession session;
        try
        {
            session = AgentSession.Create(
                request.Alias, request.Vendor, request.Role ?? AgentSession.DefaultRole, fingerprint);
        }
        catch (ArgumentException ex)
        {
            return HttpErrors.BadRequest(ex.Message);
        }

        db.AgentSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/agent/sessions/{session.Id}", ToResponse(session));
    }

    private static async Task<IResult> SetRole(
        Guid id, SetAgentSessionRoleRequest request, OvermindDbContext db, CancellationToken ct)
    {
        var role = request.Role?.Trim();
        if (role is null ||
            (!role.Equals(AgentSession.DefaultRole, StringComparison.Ordinal) &&
             !role.Equals(AgentSession.MarshalRole, StringComparison.Ordinal) &&
             !role.Equals(AgentSession.EmbeddedRole, StringComparison.Ordinal)))
        {
            return HttpErrors.BadRequest(
                $"Role must be '{AgentSession.DefaultRole}', '{AgentSession.MarshalRole}' or '{AgentSession.EmbeddedRole}'.");
        }

        var session = await db.AgentSessions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (session is null)
        {
            return HttpErrors.NotFound($"Session '{id}' was not found.");
        }

        session.SetRole(role);
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToResponse(session));
    }

    private static async Task<IResult> SetIdentity(
        Guid id, SetAgentSessionIdentityRequest request, OvermindDbContext db,
        FeatureClaimService claims, HolderLivenessService liveness, CancellationToken ct)
    {
        var session = await db.AgentSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (session is null)
        {
            return HttpErrors.NotFound($"Session '{id}' was not found.");
        }

        var alias = request.Alias?.Trim();
        var vendor = request.Vendor?.Trim();
        var aliveSince = await AliveSinceAsync(db, ct);
        // Stamp proven-dead holders before the alias doors: a dead runtime frees its alias at
        // once (owner ruling 2026-11-29), the heartbeat window is for live-but-silent only.
        await liveness.StampDeadHoldersAsync(DateTime.UtcNow, aliveSince, ct);

        var holder = await FindAliveAliasHolderAsync(db, id, alias, aliveSince, ct);
        if (holder is not null)
        {
            return HttpErrors.Conflict(AliasHeldDetail(alias, holder));
        }

        var identityChanged = !string.Equals(alias, session.Alias, StringComparison.Ordinal) ||
                              !string.Equals(vendor, session.Vendor, StringComparison.Ordinal);
        var previousAlias = session.Alias;

        try
        {
            session.SetIdentity(alias!, vendor!);
        }
        catch (ArgumentException ex)
        {
            return HttpErrors.BadRequest(ex.Message);
        }

        // The pre-check above is only the friendly answer; between it and this write another adapter can
        // land the same alias, so the claim itself carries the guard — SQLite runs the statement as one
        // atomic write, and the loser sees the winner's row and gets 0 rows back.
        // The alias claim and the held-claim re-attribution share one transaction (issue ef10a2ff):
        // a re-attribution failure rolls the alias back too, held claims stay functional under the
        // old pair, and the retry — which still sees identityChanged — heals the move.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await TryClaimAliasAsync(db, id, session.Alias, session.Vendor, aliveSince, ct))
        {
            var rival = await FindAliveAliasHolderAsync(db, id, session.Alias, aliveSince, ct);
            return HttpErrors.Conflict(rival is not null
                ? AliasHeldDetail(session.Alias, rival)
                : $"Alias '{session.Alias}' was claimed while this request was running; set the identity again.");
        }

        List<(Guid ProjectId, string Slug)> moved = [];
        if (identityChanged)
        {
            try
            {
                moved = [.. await claims.ReattributeSessionClaimsAsync(id, session.Alias, session.Vendor, ct)];
            }
            catch (DbUpdateException)
            {
                await tx.RollbackAsync(ct);
                return HttpErrors.Conflict(
                    $"Re-attribution failed; the identity change was rolled back and '{previousAlias}' " +
                    "remains in force. Set the identity again.");
            }
        }

        await tx.CommitAsync(ct);
        if (moved.Count > 0)
        {
            await claims.DispatchMaterializationAsync(moved.Select(m => m.ProjectId), ct);
        }

        return Results.Ok(new AgentSessionIdentityResponse(
            ToResponse(session),
            BuildIdentityWarnings(session.Alias, session.Vendor, [.. moved.Select(m => m.Slug)])));
    }

    // The union of project alive windows: a holder counts as alive while any project would still count it.
    private static async Task<DateTime> AliveSinceAsync(OvermindDbContext db, CancellationToken ct)
    {
        var threshold = await db.Projects
            .Select(p => (int?)p.ClaimStaleThresholdMinutes)
            .MaxAsync(ct) ?? Project.DefaultClaimStaleThresholdMinutes;

        return threshold > 0 ? DateTime.UtcNow.AddMinutes(-threshold) : DateTime.MinValue;
    }

    private static async Task<AgentSession?> FindAliveAliasHolderAsync(
        OvermindDbContext db, Guid sessionId, string? alias, DateTime aliveSince, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(alias))
        {
            return null;
        }

        return await db.AgentSessions
            .Where(s => s.Id != sessionId &&
                        s.Alias == alias &&
                        s.EndedAt == null &&
                        s.HolderDeadAt == null &&
                        s.LastSeenAt >= aliveSince)
            .FirstOrDefaultAsync(ct);
    }

    private static async Task<bool> TryClaimAliasAsync(
        OvermindDbContext db, Guid sessionId, string alias, string vendor,
        DateTime aliveSince, CancellationToken ct)
    {
        var claimed = await db.AgentSessions
            .Where(s => s.Id == sessionId &&
                        !db.AgentSessions.Any(h =>
                            h.Id != sessionId && h.Alias == alias && h.EndedAt == null &&
                            h.HolderDeadAt == null && h.LastSeenAt >= aliveSince))
            .ExecuteUpdateAsync(update => update
                .SetProperty(s => s.Alias, alias)
                .SetProperty(s => s.Vendor, vendor), ct);

        return claimed == 1;
    }

    private static string AliasHeldDetail(string? alias, AgentSession holder) =>
        $"Alias '{alias}' is held by the alive session '{holder.Alias}' by '{holder.Vendor}'; " +
        "a stale or ended holder frees the alias.";

    private static IReadOnlyList<string> BuildIdentityWarnings(
        string alias, string vendor, IReadOnlyList<string> movedSlugs)
    {
        List<string> warnings = [];

        if (alias.Equals(AgentIdentityDefaults.Alias, StringComparison.Ordinal) &&
            vendor.Equals(AgentIdentityDefaults.Vendor, StringComparison.Ordinal))
        {
            warnings.Add(
                $"The placeholder identity '{AgentIdentityDefaults.Alias}' by '{AgentIdentityDefaults.Vendor}' was set; " +
                "invent a project alias and set it again before claiming a feature or posting to wave chat.");
        }

        if (movedSlugs.Count > 0)
        {
            warnings.Add(
                $"Identity changed while holding claims: {string.Join(", ", movedSlugs)}; " +
                $"the claim snapshots now read '{alias}' by '{vendor}' and each feature logged the move.");
        }

        return warnings;
    }

    private static async Task<IResult> End(Guid id, OvermindDbContext db, CancellationToken ct)
    {
        var session = await db.AgentSessions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (session is null)
        {
            return HttpErrors.NotFound($"Session '{id}' was not found.");
        }

        session.End();
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Touch(Guid id, OvermindDbContext db, CancellationToken ct)
    {
        var session = await db.AgentSessions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (session is null)
        {
            return HttpErrors.NotFound($"Session '{id}' was not found.");
        }

        session.Beat();
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static AgentSessionResponse ToResponse(AgentSession session) =>
        new(session.Id, session.Alias, session.Vendor, session.StartedAt, session.LastSeenAt,
            session.EndedAt, session.HolderDeadAt is not null);
}

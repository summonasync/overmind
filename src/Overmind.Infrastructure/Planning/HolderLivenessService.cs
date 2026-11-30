using Microsoft.EntityFrameworkCore;
using Overmind.Core;
using Overmind.Infrastructure.Persistence;

namespace Overmind.Infrastructure.Planning;

public sealed class HolderLivenessService(OvermindDbContext db, IHolderProcessProbe probe)
{
    // Probes the fingerprinted rows that currently read alive by the heartbeat clock and stamps
    // the proven-dead ones; every Liveness() read afterwards reports them stale at once
    // (owner ruling 2026-11-29: a dead holder frees its claim immediately, no stale window).
    // Fail-open by contract: a probe error never becomes a death verdict, and the write is a
    // targeted conditional update — no full SaveChanges over the caller's change tracker.
    public async Task<int> StampDeadHoldersAsync(
        DateTime now, DateTime aliveSince, CancellationToken ct)
    {
        var candidates = await db.AgentSessions
            .Where(s => s.EndedAt == null &&
                        s.HolderDeadAt == null &&
                        s.ProcessFingerprint != null &&
                        s.LastSeenAt >= aliveSince)
            .ToListAsync(ct);

        var stamped = 0;
        foreach (var session in candidates)
        {
            ct.ThrowIfCancellationRequested();
            if (!AgentSession.TryParseFingerprint(
                    session.ProcessFingerprint, out var machineTag, out var pid, out var startUnixSeconds))
            {
                continue;
            }

            if (probe.IsAlive(machineTag, pid, startUnixSeconds) == false)
            {
                var id = session.Id;
                stamped += await db.AgentSessions
                    .Where(s => s.Id == id && s.HolderDeadAt == null)
                    .ExecuteUpdateAsync(update => update.SetProperty(s => s.HolderDeadAt, now), ct);

                // Same scoped context: keep the tracked instance's view honest for the rest of
                // the request (its Liveness() must read stale now).
                session.MarkHolderDead(now);
            }
        }

        return stamped;
    }
}

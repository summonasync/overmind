using Microsoft.EntityFrameworkCore;
using Overmind.Core;
using Overmind.Infrastructure.Persistence;

namespace Overmind.Infrastructure.Planning;

public sealed class HolderLivenessService(OvermindDbContext db, IHolderProcessProbe probe)
{
    // Probes the fingerprinted rows that currently read alive by the heartbeat clock and stamps
    // the proven-dead ones; every Liveness() read afterwards reports them stale at once
    // (owner ruling 2026-11-29: a dead holder frees its claim immediately, no stale window).
    // Fail-open by contract: nothing here may turn a probe error into a death verdict, and the
    // write paths treat a stamping failure as a no-op rather than an abort.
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
            if (!AgentSession.TryParseFingerprint(session.ProcessFingerprint, out var pid, out var start))
            {
                continue;
            }

            if (probe.IsAlive(pid, start) == false)
            {
                session.MarkHolderDead(now);
                stamped++;
            }
        }

        if (stamped > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        return stamped;
    }
}

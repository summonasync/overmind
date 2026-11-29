using Microsoft.EntityFrameworkCore;
using Overmind.Infrastructure.Persistence;

namespace Overmind.Host.Api;

public sealed class SessionTouchMiddleware(RequestDelegate next)
{
    public const string PreTouchLastSeenKey = "Overmind:PreTouchLastSeenAt";

    // Gates that run after this middleware need the caller's pre-touch liveness; the stored
    // LastSeenAt is already freshened by the time they read it.
    public static DateTime? PreTouchLastSeenOf(HttpRequest request) =>
        request.HttpContext.Items.TryGetValue(PreTouchLastSeenKey, out var seen) && seen is DateTime stamp
            ? stamp
            : null;

    public async Task InvokeAsync(HttpContext context, OvermindDbContext db)
    {
        if (SessionHeader.TryRead(context.Request, out var sessionId))
        {
            var session = await db.AgentSessions
                .FirstOrDefaultAsync(s => s.Id == sessionId, context.RequestAborted);
            if (session is not null)
            {
                if (session.EndedAt is null)
                {
                    context.Items[PreTouchLastSeenKey] = session.LastSeenAt;
                }

                // The adapter stamps its session header on keep-alive posts too, so liveness
                // traffic must not resurrect a holder the process probe has proven dead:
                // /sessions/{id}/touch beats, everything else is a live request and touches.
                var keepAlive = context.Request.Path.StartsWithSegments("/api/agent/sessions") &&
                    context.Request.Path.Value!.Contains("/touch", StringComparison.OrdinalIgnoreCase);
                if (keepAlive)
                {
                    session.Beat();
                }
                else
                {
                    session.Touch();
                }

                await db.SaveChangesAsync(context.RequestAborted);
            }
        }

        await next(context);
    }
}

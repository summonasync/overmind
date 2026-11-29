using System.Diagnostics;
using Overmind.Core;

namespace Overmind.Infrastructure.Planning;

public interface IHolderProcessProbe
{
    // true = same process still running; false = proven gone (pid absent or reused);
    // null = unknown (foreign machine, permission denied, unsupported platform).
    bool? IsAlive(string machineTag, int pid, long startUnixSeconds);
}

public sealed class SystemHolderProcessProbe : IHolderProcessProbe
{
    // The adapter truncates its start time to whole seconds; rounding between capture sites
    // never exceeds a second on the same machine, so a 2s window absorbs clock jitter while
    // still rejecting pid reuse (a recycled pid starts days/minutes apart, practically never ≤2s).
    private const long SkewToleranceSeconds = 2;

    private static readonly string SelfMachineTag = AgentSession.MachineTag(Environment.MachineName);

    public bool? IsAlive(string machineTag, int pid, long startUnixSeconds)
    {
        // Pids are per-machine: a stamp from another box (ssh tunnel on OVERMIND_API_URL still
        // arrives as loopback) must never be read as a local death verdict.
        if (!string.Equals(machineTag, SelfMachineTag, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            var started = new DateTimeOffset(process.StartTime.ToUniversalTime()).ToUnixTimeSeconds();
            return Math.Abs(started - startUnixSeconds) <= SkewToleranceSeconds;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}

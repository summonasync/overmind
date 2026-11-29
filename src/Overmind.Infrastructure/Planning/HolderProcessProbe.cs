using System.Diagnostics;

namespace Overmind.Infrastructure.Planning;

public interface IHolderProcessProbe
{
    // true = same process still running; false = proven gone (pid absent or reused);
    // null = unknown (unparseable fingerprint, permission denied, unsupported platform).
    bool? IsAlive(int pid, long startUnixSeconds);
}

public sealed class SystemHolderProcessProbe : IHolderProcessProbe
{
    // The adapter truncates its start time to whole seconds; rounding between capture sites
    // never exceeds a second on the same machine, so a 2s window absorbs clock jitter while
    // still rejecting pid reuse (a recycled pid starts days/minutes apart, practically never ≤2s).
    private const long SkewToleranceSeconds = 2;

    public bool? IsAlive(int pid, long startUnixSeconds)
    {
        try
        {
            var process = Process.GetProcessById(pid);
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

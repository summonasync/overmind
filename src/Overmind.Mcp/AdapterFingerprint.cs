using System.Diagnostics;

namespace Overmind.Mcp;

// Runtime process identity stamped on every registration (issue 02f6678c): "<pid>:<start-time unix
// seconds>" of the parent runtime — two terminals in one workspace differ here, which is what the
// workspace stamp alone could not tell apart. Subagents under one runtime share the parent, so the
// 258 orchestrator-row contract survives. Fallback chain: parent unreadable → the adapter's own
// process; both failed → null, which keeps the host's legacy trust rule.
public static class AdapterFingerprint
{
    public static string? Value { get; private set; }

    public static void Resolve(IParentProcessIdSource parentProcessId)
    {
        Value = FromProcess(parentProcessId.Resolve()) ?? FromProcess(Environment.ProcessId);
    }

    private static string? FromProcess(int? pid)
    {
        if (pid is not > 0)
        {
            return null;
        }

        var value = pid.Value;
        try
        {
            var process = Process.GetProcessById(value);
            var started = new DateTimeOffset(process.StartTime.ToUniversalTime()).ToUnixTimeSeconds();
            return $"{value}:{started}";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
            or NotSupportedException or PlatformNotSupportedException
            or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}

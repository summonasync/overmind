using System.Diagnostics;

namespace Overmind.Mcp;

// Runtime process identity stamped on every registration (issue 02f6678c):
// "<machine-tag>:<pid>:<start-time unix seconds>" of the parent runtime — two terminals in one
// workspace differ by pid, and the machine tag keeps an over-tunnel host from reading a foreign
// pid namespace as a local death verdict. Subagents under one runtime share the parent, so the
// 258 orchestrator-row contract survives. Fallback: parent unreadable → the adapter's own
// process; both failed → null (legacy trust rule). The machine-tag rule mirrors
// AgentSession.MachineTag; the adapter references no project, so the shape is held by contract
// tests (AdapterFingerprintTests), the same discipline as EntryType.
public static class AdapterFingerprint
{
    public static string? Value { get; private set; }

    public static string BuildMachineTag(string machineName)
    {
        var chars = machineName.Trim().ToLowerInvariant()
            .Where(char.IsLetterOrDigit)
            .Take(12)
            .ToArray();

        return chars.Length == 0 ? "local" : new string(chars);
    }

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
            using var process = Process.GetProcessById(value);
            var started = new DateTimeOffset(process.StartTime.ToUniversalTime()).ToUnixTimeSeconds();
            return $"{BuildMachineTag(Environment.MachineName)}:{value}:{started}";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
            or NotSupportedException or PlatformNotSupportedException
            or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}

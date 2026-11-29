using Shouldly;
using Xunit;

namespace Overmind.Mcp.Tests;

[Collection(nameof(ProcessEnvironment))]
public sealed class AdapterFingerprintTests
{
    private sealed class FixedParent(int? pid) : IParentProcessIdSource
    {
        public int? Resolve() => pid;
    }

    [Fact]
    public void Resolve_KnownParent_ParentIdentityWins()
    {
        AdapterFingerprint.Resolve(new FixedParent(Environment.ProcessId));

        var value = AdapterFingerprint.Value;
        value.ShouldNotBeNull();
        var parts = value.Split(':');
        parts.Length.ShouldBe(2);
        int.Parse(parts[0]).ShouldBe(Environment.ProcessId);
        long.Parse(parts[1]).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Resolve_UnknownParent_FallsBackToOwnProcess()
    {
        AdapterFingerprint.Resolve(new FixedParent(null));

        var parts = AdapterFingerprint.Value!.Split(':');
        int.Parse(parts[0]).ShouldBe(Environment.ProcessId);
    }

    [Fact]
    public void Resolve_GoneParent_FallsBackToOwnProcess()
    {
        AdapterFingerprint.Resolve(new FixedParent(int.MaxValue - 1));

        var parts = AdapterFingerprint.Value!.Split(':');
        int.Parse(parts[0]).ShouldBe(Environment.ProcessId);
    }
}

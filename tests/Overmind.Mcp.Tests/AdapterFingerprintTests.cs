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
        parts.Length.ShouldBe(3);
        parts[0].ShouldBe(AdapterFingerprint.BuildMachineTag(Environment.MachineName));
        int.Parse(parts[1]).ShouldBe(Environment.ProcessId);
        long.Parse(parts[2]).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Resolve_UnknownParent_FallsBackToOwnProcess()
    {
        AdapterFingerprint.Resolve(new FixedParent(null));

        var parts = AdapterFingerprint.Value!.Split(':');
        parts.Length.ShouldBe(3);
        int.Parse(parts[1]).ShouldBe(Environment.ProcessId);
    }

    [Fact]
    public void Resolve_GoneParent_FallsBackToOwnProcess()
    {
        AdapterFingerprint.Resolve(new FixedParent(int.MaxValue - 1));

        var parts = AdapterFingerprint.Value!.Split(':');
        parts.Length.ShouldBe(3);
        int.Parse(parts[1]).ShouldBe(Environment.ProcessId);
    }

    [Theory]
    [InlineData(" DESKTOP-Ab12 ", "desktopab12")]
    [InlineData("a.b.local", "ablocal")]
    [InlineData("0123456789abcdefgh", "0123456789ab")]
    [InlineData("  ", "local")]
    public void BuildMachineTag_MirrorsTheHostRule(string name, string expected)
    {
        // The adapter references no project; this mirrors AgentSession.MachineTag and is the
        // contract pin keeping the two rules from drifting apart (EntryType precedent).
        AdapterFingerprint.BuildMachineTag(name).ShouldBe(expected);
    }
}

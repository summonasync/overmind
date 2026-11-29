using Overmind.Core;
using Shouldly;
using Xunit;

namespace Overmind.Core.Tests.Entities;

public class AgentSessionTests
{
    [Fact]
    public void Create_SetsDefaultsAndTrimsIdentity()
    {
        var before = DateTime.UtcNow;

        var session = AgentSession.Create("  Dan  ", "qwen");

        session.Id.ShouldNotBe(Guid.Empty);
        session.Alias.ShouldBe("Dan");
        session.Vendor.ShouldBe("qwen");
        session.StartedAt.ShouldBeGreaterThanOrEqualTo(before);
        session.LastSeenAt.ShouldBe(session.StartedAt);
        session.EndedAt.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Create_EmptyAlias_Throws(string? alias)
    {
        Should.Throw<ArgumentException>(() => AgentSession.Create(alias!, "qwen"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Create_EmptyVendor_Throws(string? vendor)
    {
        Should.Throw<ArgumentException>(() => AgentSession.Create("Dan", vendor!));
    }

    [Theory]
    [InlineData(33, 5)]
    [InlineData(5, 33)]
    public void Create_IdentityOverCap_Throws(int aliasLength, int vendorLength)
    {
        Should.Throw<ArgumentException>(() =>
            AgentSession.Create(new string('a', aliasLength), new string('b', vendorLength)));
    }

    [Fact]
    public void Touch_UpdatesLastSeenAt()
    {
        var session = AgentSession.Restore(Guid.NewGuid(), "Dan", "qwen",
            DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddHours(-1));
        var before = DateTime.UtcNow;

        session.Touch();

        session.LastSeenAt.ShouldBeGreaterThanOrEqualTo(before);
        session.EndedAt.ShouldBeNull();
    }

    [Fact]
    public void Touch_EndedSession_KeepsLastSeenAt()
    {
        var endedAt = DateTime.UtcNow.AddMinutes(-5);
        var lastSeenAt = DateTime.UtcNow.AddMinutes(-10);
        var session = AgentSession.Restore(Guid.NewGuid(), "Dan", "qwen",
            DateTime.UtcNow.AddHours(-1), lastSeenAt, endedAt);

        session.Touch();

        session.LastSeenAt.ShouldBe(lastSeenAt);
    }

    [Fact]
    public void End_SetsEndedAtOnce()
    {
        var session = AgentSession.Create("Dan", "qwen");

        session.End();
        var endedAt = session.EndedAt;

        session.End();

        session.EndedAt.ShouldBe(endedAt);
        endedAt.ShouldNotBeNull();
        endedAt!.Value.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public void Restore_RoundTripsAllFields()
    {
        var id = Guid.NewGuid();
        var startedAt = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var lastSeenAt = new DateTime(2026, 9, 30, 9, 30, 0, DateTimeKind.Utc);
        var endedAt = new DateTime(2026, 9, 30, 9, 31, 0, DateTimeKind.Utc);

        var session = AgentSession.Restore(id, "Dan", "qwen", startedAt, lastSeenAt, endedAt);

        session.Id.ShouldBe(id);
        session.Alias.ShouldBe("Dan");
        session.Vendor.ShouldBe("qwen");
        session.StartedAt.ShouldBe(startedAt);
        session.LastSeenAt.ShouldBe(lastSeenAt);
        session.EndedAt.ShouldBe(endedAt);
    }

    [Fact]
    public void Liveness_EndedSession_ReturnsEndedRegardlessOfAge()
    {
        var session = AgentSession.Restore(Guid.NewGuid(), "Dan", "qwen",
            DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddMinutes(1), DateTime.UtcNow.AddMinutes(1));

        session.Liveness(DateTime.UtcNow, 15).ShouldBe(AgentSessionLiveness.Ended);
        session.Liveness(DateTime.UtcNow, 0).ShouldBe(AgentSessionLiveness.Ended);
    }

    [Fact]
    public void Liveness_RecentLastSeen_ReturnsAlive()
    {
        var session = AgentSession.Restore(Guid.NewGuid(), "Dan", "qwen",
            DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddMinutes(-14));

        session.Liveness(DateTime.UtcNow, 15).ShouldBe(AgentSessionLiveness.Alive);
    }

    [Fact]
    public void Liveness_LastSeenOlderThanThreshold_ReturnsStale()
    {
        var session = AgentSession.Restore(Guid.NewGuid(), "Dan", "qwen",
            DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddMinutes(-16));

        session.Liveness(DateTime.UtcNow, 15).ShouldBe(AgentSessionLiveness.Stale);
    }

    [Fact]
    public void Liveness_ZeroThreshold_DisablesStale()
    {
        var session = AgentSession.Restore(Guid.NewGuid(), "Dan", "qwen",
            DateTime.UtcNow.AddDays(-2), DateTime.UtcNow.AddHours(-5));

        session.Liveness(DateTime.UtcNow, 0).ShouldBe(AgentSessionLiveness.Alive);
    }

    [Fact]
    public void Create_DefaultsRoleToWorker()
    {
        var session = AgentSession.Create("Dan", "qwen");

        session.Role.ShouldBe(AgentSession.DefaultRole);
    }

    [Fact]
    public void Create_AcceptsMarshalRole_AndTrimsIt()
    {
        var session = AgentSession.Create("Dan", "qwen", "  marshal  ");

        session.Role.ShouldBe(AgentSession.MarshalRole);
    }

    [Theory]
    [InlineData("worker")]
    [InlineData("Marshal")]
    [InlineData("admiral")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_UnknownRoleNormalizesToWorker(string? role)
    {
        var session = AgentSession.Create("Dan", "qwen", role!);

        session.Role.ShouldBe(AgentSession.DefaultRole);
    }

    [Fact]
    public void SetRole_NormalizesAndUpdates()
    {
        var session = AgentSession.Create("Dan", "qwen");

        session.SetRole(" marshal ");
        session.Role.ShouldBe(AgentSession.MarshalRole);

        session.SetRole("overlord");
        session.Role.ShouldBe(AgentSession.DefaultRole);
    }

    [Fact]
    public void RenameAlias_OnPlaceholderSession_Renames()
    {
        var session = AgentSession.Create(AgentSession.PlaceholderAlias, "unknown");

        session.RenameAlias("  guldan  ");

        session.Alias.ShouldBe("guldan");
    }

    [Fact]
    public void RenameAlias_OnRealIdentity_Throws()
    {
        var session = AgentSession.Create("Dan", "qwen");

        Should.Throw<InvalidOperationException>(() => session.RenameAlias("guldan"));
        session.Alias.ShouldBe("Dan");
    }

    [Fact]
    public void SetIdentity_RealToReal_ReplacesIdentity()
    {
        var session = AgentSession.Create("Dan", "qwen");

        session.SetIdentity("  guldan  ", "  kimi  ");

        session.Alias.ShouldBe("guldan");
        session.Vendor.ShouldBe("kimi");
    }

    [Fact]
    public void SetIdentity_PlaceholderToReal_Succeeds()
    {
        var session = AgentSession.Create(AgentSession.PlaceholderAlias, "unknown");

        session.SetIdentity("guldan", "kimi");

        session.Alias.ShouldBe("guldan");
        session.Vendor.ShouldBe("kimi");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void SetIdentity_EmptyAlias_Throws(string? alias)
    {
        var session = AgentSession.Create("Dan", "qwen");

        Should.Throw<ArgumentException>(() => session.SetIdentity(alias!, "kimi"));
        session.Alias.ShouldBe("Dan");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void SetIdentity_EmptyVendor_Throws(string? vendor)
    {
        var session = AgentSession.Create("Dan", "qwen");

        Should.Throw<ArgumentException>(() => session.SetIdentity("guldan", vendor!));
        session.Vendor.ShouldBe("qwen");
    }

    [Theory]
    [InlineData(33, 5)]
    [InlineData(5, 33)]
    public void SetIdentity_IdentityOverCap_Throws(int aliasLength, int vendorLength)
    {
        var session = AgentSession.Create("Dan", "qwen");

        Should.Throw<ArgumentException>(() =>
            session.SetIdentity(new string('a', aliasLength), new string('b', vendorLength)));
    }

    [Fact]
    public void SetIdentity_InvalidVendor_KeepsOriginalAlias()
    {
        var session = AgentSession.Create("Dan", "qwen");

        Should.Throw<ArgumentException>(() => session.SetIdentity("guldan", "  "));

        session.Alias.ShouldBe("Dan");
        session.Vendor.ShouldBe("qwen");
    }

    [Fact]
    public void Restore_RoundTripsRole()
    {
        var session = AgentSession.Restore(Guid.NewGuid(), "Dan", "qwen",
            DateTime.UtcNow.AddHours(-1), DateTime.UtcNow, null, "marshal");

        session.Role.ShouldBe(AgentSession.MarshalRole);
    }

    [Fact]
    public void Restore_DefaultsRoleToWorker()
    {
        var session = AgentSession.Restore(Guid.NewGuid(), "Dan", "qwen",
            DateTime.UtcNow.AddHours(-1), DateTime.UtcNow);

        session.Role.ShouldBe(AgentSession.DefaultRole);
    }

    [Fact]
    public void AdvanceReplyCursor_MovesForwardOnly()
    {
        var session = AgentSession.Create("Dan", "qwen");

        session.ReplyCursorAt.ShouldBeNull();

        var start = DateTime.UtcNow.AddMinutes(-10);
        session.AdvanceReplyCursor(start);
        session.ReplyCursorAt.ShouldBe(start);

        session.AdvanceReplyCursor(start.AddMinutes(-5));
        session.ReplyCursorAt.ShouldBe(start);

        session.AdvanceReplyCursor(start.AddMinutes(5));
        session.ReplyCursorAt.ShouldBe(start.AddMinutes(5));
    }

    [Fact]
    public void Create_TrimsFingerprint()
    {
        var session = AgentSession.Create("Dan", "qwen", processFingerprint: "  412:1764400000  ");

        session.ProcessFingerprint.ShouldBe("412:1764400000");
    }

    [Fact]
    public void Create_FingerprintOverCap_Throws()
    {
        Should.Throw<ArgumentException>(() =>
            AgentSession.Create("Dan", "qwen", processFingerprint: new string('9', 65)));
    }

    [Fact]
    public void MatchesFingerprint_NullStored_NeverMatches()
    {
        var session = AgentSession.Create("Dan", "qwen");

        session.MatchesFingerprint("412:1764400000").ShouldBeFalse();
    }

    [Fact]
    public void MatchesFingerprint_OrdinalAndTrimmed()
    {
        var session = AgentSession.Create("Dan", "qwen", processFingerprint: "412:1764400000");

        session.MatchesFingerprint(" 412:1764400000 ").ShouldBeTrue();
        session.MatchesFingerprint("412:1764400001").ShouldBeFalse();
        session.MatchesFingerprint("413:1764400000").ShouldBeFalse();
        session.MatchesFingerprint(null).ShouldBeFalse();
    }

    [Fact]
    public void AdoptFingerprint_OverwritesAndNormalizes()
    {
        var session = AgentSession.Create("Dan", "qwen", processFingerprint: "1:1");

        session.AdoptFingerprint(" 2:2 ");

        session.ProcessFingerprint.ShouldBe("2:2");
        session.AdoptFingerprint(null);
        session.ProcessFingerprint.ShouldBeNull();
    }

    [Fact]
    public void MarkHolderDead_IsIdempotentStamp()
    {
        var session = AgentSession.Create("Dan", "qwen");
        var first = DateTime.UtcNow.AddMinutes(-2);
        var later = DateTime.UtcNow;

        session.MarkHolderDead(first);
        session.MarkHolderDead(later);

        session.HolderDeadAt.ShouldBe(first);
    }

    [Fact]
    public void Liveness_DeadHolderIsStaleEvenFreshHeartbeat()
    {
        var session = AgentSession.Create("Dan", "qwen");
        session.MarkHolderDead(DateTime.UtcNow);

        session.Liveness(DateTime.UtcNow, staleThresholdMinutes: 15).ShouldBe(AgentSessionLiveness.Stale);
    }

    [Fact]
    public void Liveness_DeadAndEndedIsEnded()
    {
        var session = AgentSession.Create("Dan", "qwen");
        session.MarkHolderDead(DateTime.UtcNow.AddMinutes(-1));
        session.End();

        session.Liveness(DateTime.UtcNow, staleThresholdMinutes: 15).ShouldBe(AgentSessionLiveness.Ended);
    }

    [Fact]
    public void Touch_ClearsDeadStamp_LivenessRestores()
    {
        var session = AgentSession.Create("Dan", "qwen");
        session.MarkHolderDead(DateTime.UtcNow);

        session.Touch();

        session.HolderDeadAt.ShouldBeNull();
        session.Liveness(DateTime.UtcNow, staleThresholdMinutes: 15).ShouldBe(AgentSessionLiveness.Alive);
    }

    [Fact]
    public void Beat_KeepsDeadStamp()
    {
        var session = AgentSession.Create("Dan", "qwen");
        var deadAt = DateTime.UtcNow.AddMinutes(-1);
        session.MarkHolderDead(deadAt);
        var before = DateTime.UtcNow;

        session.Beat();

        session.HolderDeadAt.ShouldBe(deadAt);
        session.LastSeenAt.ShouldBeGreaterThanOrEqualTo(before);
    }

    [Theory]
    [InlineData(null, "", 0, false)]
    [InlineData("", "", 0, false)]
    [InlineData("agent", "", 0, false)]
    [InlineData("host:42", "", 0, false)]
    [InlineData("host:42:", "", 0, false)]
    [InlineData("host::42", "", 0, false)]
    [InlineData("::42", "", 0, false)]
    [InlineData("host:abc:42", "", 0, false)]
    [InlineData("host:0:42", "", 0, false)]
    [InlineData("host:-1:42", "", 0, false)]
    [InlineData("host:42:abc", "", 0, false)]
    [InlineData("host:42:0", "", 0, false)]
    [InlineData("host:42::42", "", 0, false)]
    [InlineData("host:42:1764400000", "host", 42, true)]
    [InlineData(" host : 42 : 1764400000 ", "host", 42, true)]
    public void TryParseFingerprint_GuardsGrammar(
        string? fingerprint, string expectedTag, int expectedPid, bool expected)
    {
        var parsed = AgentSession.TryParseFingerprint(
            fingerprint, out var machineTag, out var pid, out var startUnixSeconds);

        parsed.ShouldBe(expected);
        machineTag.ShouldBe(expectedTag);
        pid.ShouldBe(expectedPid);
        if (expected)
        {
            startUnixSeconds.ShouldBe(1764400000);
        }
    }

    [Theory]
    [InlineData(" DESKTOP-Ab12 ", "desktopab12")]
    [InlineData("a.b.local", "ablocal")]
    [InlineData("0123456789abcdefgh", "0123456789ab")]
    [InlineData("  ", "local")]
    [InlineData("", "local")]
    public void MachineTag_NormalizesToLetterDigitsPrefix(string name, string expected)
    {
        AgentSession.MachineTag(name).ShouldBe(expected);
    }
}

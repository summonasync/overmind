namespace Overmind.Core;

public sealed class AgentSession
{
    public const int MaxIdentityLength = 32;
    public const int MaxFingerprintLength = 64;
    public const string PlaceholderAlias = "agent";
    public const string MarshalRole = "marshal";
    public const string EmbeddedRole = "embedded";
    public const string DefaultRole = "worker";

    private AgentSession()
    {
    }

    public Guid Id { get; private set; }
    public string Alias { get; private set; } = string.Empty;
    public string Vendor { get; private set; } = string.Empty;
    public string Role { get; private set; } = DefaultRole;
    public DateTime StartedAt { get; private set; }
    public DateTime LastSeenAt { get; private set; }
    public DateTime? EndedAt { get; private set; }
    public DateTime? ReplyCursorAt { get; private set; }
    public string? ProcessFingerprint { get; private set; }
    public DateTime? HolderDeadAt { get; private set; }

    public static AgentSession Create(
        string alias, string vendor, string role = DefaultRole, string? processFingerprint = null)
    {
        var now = DateTime.UtcNow;
        return new AgentSession
        {
            Id = Guid.NewGuid(),
            Alias = NormalizeIdentity(alias, nameof(alias)),
            Vendor = NormalizeIdentity(vendor, nameof(vendor)),
            Role = NormalizeRole(role),
            StartedAt = now,
            LastSeenAt = now,
            ProcessFingerprint = NormalizeFingerprint(processFingerprint)
        };
    }

    public static AgentSession Restore(
        Guid id,
        string alias,
        string vendor,
        DateTime startedAt,
        DateTime lastSeenAt,
        DateTime? endedAt = null,
        string role = DefaultRole)
    {
        return new AgentSession
        {
            Id = id,
            Alias = NormalizeIdentity(alias, nameof(alias)),
            Vendor = NormalizeIdentity(vendor, nameof(vendor)),
            Role = NormalizeRole(role),
            StartedAt = startedAt,
            LastSeenAt = lastSeenAt,
            EndedAt = endedAt
        };
    }

    public void Touch()
    {
        if (EndedAt is not null)
        {
            return;
        }

        LastSeenAt = DateTime.UtcNow;

        // A request from the session row is proof of life for its holder — an un-hung process
        // clears its dead stamp; the register match leg is the other resurrection door.
        HolderDeadAt = null;
    }

    // Keep-alive traffic (heartbeat POSTs, throttled touch pings): refreshes the heartbeat clock
    // but never resurrects a holder the process probe has proven dead — a stuck adapter child must
    // not hold its dead runtime's claims open forever.
    public void Beat()
    {
        if (EndedAt is not null)
        {
            return;
        }

        LastSeenAt = DateTime.UtcNow;
    }

    public void End() => EndedAt ??= DateTime.UtcNow;

    // Un-ends a row whose session came back (claim re-adopt path): Touch stays a no-op on ended
    // rows by design, so healing needs its own verb; StartedAt stays historical on purpose.
    public void Reactivate()
    {
        EndedAt = null;
        LastSeenAt = DateTime.UtcNow;
    }

    public void AdvanceReplyCursor(DateTime at)
    {
        if (ReplyCursorAt is null || at > ReplyCursorAt)
        {
            ReplyCursorAt = at;
        }
    }

    public void SetRole(string role) => Role = NormalizeRole(role);

    // Fingerprint = "<machine-tag>:<pid>:<start-time unix seconds>" of the owning runtime process.
    // It proves WHO is reconnecting (register resume, issue 02f6678c) and lets the host probe
    // whether that process still lives; a dead holder's claims go stale at once (owner ruling
    // 2026-11-29). The machine tag keeps an over-tunnel host from probing foreign pid namespaces.
    public void AdoptFingerprint(string? fingerprint) => ProcessFingerprint = NormalizeFingerprint(fingerprint);

    public bool MatchesFingerprint(string? fingerprint) =>
        ProcessFingerprint is not null &&
        string.Equals(ProcessFingerprint, NormalizeFingerprint(fingerprint), StringComparison.Ordinal);

    // Idempotent: the stamp survives, so a later pid reuse cannot resurrect a dead holder's claims;
    // only a register write on a matching fingerprint (same machine, same process) clears it.
    public void MarkHolderDead(DateTime now) => HolderDeadAt ??= now;

    public static string MachineTag(string machineName)
    {
        var chars = machineName.Trim().ToLowerInvariant()
            .Where(char.IsLetterOrDigit)
            .Take(12)
            .ToArray();

        return chars.Length == 0 ? "local" : new string(chars);
    }

    public static string? NormalizeFingerprint(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > MaxFingerprintLength)
        {
            throw new ArgumentException(
                $"Process fingerprint '{trimmed}' exceeds the {MaxFingerprintLength} character cap.", nameof(value));
        }

        return trimmed;
    }

    public static bool TryParseFingerprint(
        string? fingerprint, out string machineTag, out int pid, out long startUnixSeconds)
    {
        machineTag = string.Empty;
        pid = 0;
        startUnixSeconds = 0;
        if (string.IsNullOrWhiteSpace(fingerprint))
        {
            return false;
        }

        var parts = fingerprint.Trim().Split(':');
        if (parts.Length != 3 ||
            parts[0].Trim().Length == 0 ||
            !int.TryParse(parts[1].Trim(), out pid) || pid <= 0 ||
            !long.TryParse(parts[2].Trim(), out startUnixSeconds) || startUnixSeconds <= 0)
        {
            machineTag = string.Empty;
            pid = 0;
            return false;
        }

        machineTag = parts[0].Trim().ToLowerInvariant();
        return true;
    }

    public void RenameAlias(string alias)
    {
        if (!Alias.Equals(PlaceholderAlias, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Only the placeholder '{PlaceholderAlias}' session can be renamed; this session is '{Alias}'.");
        }

        Alias = NormalizeIdentity(alias, nameof(alias));
    }

    public void SetIdentity(string alias, string vendor)
    {
        var normalizedAlias = NormalizeIdentity(alias, nameof(alias));
        var normalizedVendor = NormalizeIdentity(vendor, nameof(vendor));

        Alias = normalizedAlias;
        Vendor = normalizedVendor;
    }

    public AgentSessionLiveness Liveness(
        DateTime now, int staleThresholdMinutes, DateTime? observedLastSeenAt = null)
    {
        if (EndedAt is not null)
        {
            return AgentSessionLiveness.Ended;
        }

        // A holder process proven dead is stale at once (owner ruling 2026-11-29): the heartbeat
        // window only covers live-but-silent processes.
        if (HolderDeadAt is not null)
        {
            return AgentSessionLiveness.Stale;
        }

        var lastSeen = observedLastSeenAt ?? LastSeenAt;
        if (staleThresholdMinutes > 0 && now - lastSeen > TimeSpan.FromMinutes(staleThresholdMinutes))
        {
            return AgentSessionLiveness.Stale;
        }

        return AgentSessionLiveness.Alive;
    }

    private static string NormalizeIdentity(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Agent identity must not be empty.", paramName);
        }

        var trimmed = value.Trim();
        if (trimmed.Length > MaxIdentityLength)
        {
            throw new ArgumentException(
                $"Agent identity '{trimmed}' exceeds the {MaxIdentityLength} character cap.", paramName);
        }

        return trimmed;
    }

    public static string NormalizeRole(string role)
    {
        var trimmed = role?.Trim();
        if (trimmed is null)
        {
            return DefaultRole;
        }

        if (trimmed.Equals(MarshalRole, StringComparison.Ordinal))
        {
            return MarshalRole;
        }

        return trimmed.Equals(EmbeddedRole, StringComparison.Ordinal) ? EmbeddedRole : DefaultRole;
    }
}

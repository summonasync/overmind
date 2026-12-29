namespace Overmind.Core;

public sealed class PlanningFeature
{
    public const int MaxCodeSurfaces = 16;
    public const int MaxCodeSurfaceLength = 200;

    private PlanningFeature()
    {
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Slug { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public PlanningFeatureStatus Status { get; private set; }
    public FeaturePriority Priority { get; private set; } = FeaturePriority.P2;
    public int QueuePosition { get; private set; }
    public string? ClaimedByAlias { get; private set; }
    public string? ClaimedByVendor { get; private set; }
    public DateTime? ClaimedAt { get; private set; }
    public Guid? ClaimSessionId { get; private set; }
    public bool ClaimedByHuman { get; private set; }
    public string? PinnedBranch { get; private set; }
    public string? PinnedWorktreePath { get; private set; }
    public string? Lane { get; private set; }
    public string? CodeSurfaces { get; private set; }
    public double? EstimateHours { get; private set; }
    public string? EstimateSize { get; private set; }
    public string? EstimateBucket { get; private set; }
    public DateTime? EstimatedAt { get; private set; }
    public string? EstimatedBy { get; private set; }
    public Guid? EpicId { get; private set; }
    public int? EpicOrder { get; private set; }
    public int Version { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public List<PlanningArtifact> Artifacts { get; private set; } = [];
    public List<PlanningFeatureDependency> BlockedBy { get; private set; } = [];

    public static PlanningFeature Create(
        Guid projectId, string slug, string title, string body,
        FeaturePriority priority = FeaturePriority.P2)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var now = DateTime.UtcNow;
        return new PlanningFeature
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            Slug = slug.Trim(),
            Title = title.Trim(),
            Body = body ?? string.Empty,
            Status = PlanningFeatureStatus.Draft,
            Priority = priority,
            Version = 1,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public static PlanningFeature Restore(
        Guid projectId,
        string slug,
        string title,
        string body,
        PlanningFeatureStatus status,
        int version,
        DateTime createdAt,
        DateTime updatedAt,
        FeaturePriority priority = FeaturePriority.P2,
        double? estimateHours = null,
        string? estimateSize = null,
        string? estimateBucket = null,
        DateTime? estimatedAt = null,
        string? estimatedBy = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        return new PlanningFeature
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            Slug = slug.Trim(),
            Title = title.Trim(),
            Body = body,
            Status = status,
            Priority = priority,
            Version = version,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt,
            EstimateHours = estimateHours,
            EstimateSize = estimateSize,
            EstimateBucket = estimateBucket,
            EstimatedAt = estimatedAt,
            EstimatedBy = estimatedBy
        };
    }

    public void Update(string? title, string? body, string? logNote = null, PlanningLogSource? source = null)
    {
        RequireLogHistoryAppendable(body ?? Body);

        if (title is not null)
        {
            Title = title.Trim();
        }

        if (body is not null)
        {
            Body = body;
        }

        if (!string.IsNullOrWhiteSpace(logNote))
        {
            Body = PlanningLog.Append(Body, logNote, source: source);
        }

        UpdatedAt = DateTime.UtcNow;

        if (Status != PlanningFeatureStatus.Draft)
        {
            Version++;
        }
    }

    private void RequireLogHistoryAppendable(string incomingBody)
    {
        var stored = PlanningLog.Parse(Body);
        if (stored.Count == 0)
        {
            return;
        }

        var incoming = PlanningLog.Parse(incomingBody);
        var shared = Math.Min(stored.Count, incoming.Count);

        for (var i = 0; i < shared; i++)
        {
            if (stored[i] != incoming[i])
            {
                throw PlanningException.LogHistoryNotAppendable(i, stored.Count, incoming.Count);
            }
        }

        if (incoming.Count < stored.Count)
        {
            throw PlanningException.LogHistoryNotAppendable(incoming.Count, stored.Count, incoming.Count);
        }
    }

    public void PatchSection(
        string section, string? content, bool remove, string? reason,
        string logNote, PlanningLogSource source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(section);
        ArgumentException.ThrowIfNullOrWhiteSpace(logNote);

        if (string.Equals(section, "log", StringComparison.OrdinalIgnoreCase))
        {
            throw PlanningException.PatchLogSectionNotReplaceable();
        }

        if (remove && string.IsNullOrWhiteSpace(reason))
        {
            throw PlanningException.PatchRemoveReasonRequired(section);
        }

        if (!PlanningSections.TryFind(section, Body, out _))
        {
            if (!PlanningSections.IsNameParseable(section))
            {
                throw PlanningException.PatchSectionNameNotParseable(section);
            }

            var inlineOnly = !remove && PlanningSectionCanonicalizer.HasInlineSection(section, Body);
            if (remove || inlineOnly)
            {
                throw PlanningException.PatchSectionNotFound(
                    section,
                    PlanningSections.List(Body),
                    inlineOnly ? PlanningException.InlineSectionHint(section) : null);
            }

            Body = PlanningSections.Insert(
                section, Body, content is null ? null : PlanningSectionCanonicalizer.Canonicalize(content));
            Update(null, null, logNote, source);
            return;
        }

        if (!remove && content is null)
        {
            throw PlanningException.SectionContentRequiredForReplace(section);
        }

        Body = remove
            ? PlanningSections.Remove(section, Body, PlanningHeadingSections.TombstoneLine(reason!))
            : PlanningSections.Replace(section, Body, PlanningSectionCanonicalizer.Canonicalize(content!));
        Update(null, null, logNote, source);
    }

    public void SetStatus(PlanningFeatureStatus status)
    {
        Status = status;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetStatus(PlanningFeatureStatus status, string logNote, PlanningLogSource source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logNote);

        Body = PlanningLog.Append(Body, logNote, source: source);
        SetStatus(status);
    }

    public void Claim(string alias, string vendor, Guid sessionId, DateTime now, bool byHuman = false)
    {
        if (Status == PlanningFeatureStatus.Done)
        {
            throw PlanningException.FeatureClaimRefused(Slug);
        }

        ClaimedByAlias = NormalizeIdentity(alias);
        ClaimedByVendor = NormalizeIdentity(vendor);
        ClaimedAt = now;
        ClaimSessionId = sessionId;
        ClaimedByHuman = byHuman;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Release()
    {
        ClaimedByAlias = null;
        ClaimedByVendor = null;
        ClaimedAt = null;
        ClaimSessionId = null;
        ClaimedByHuman = false;
        UpdatedAt = DateTime.UtcNow;
    }

    // The display pair follows the session that holds the claim; the claim time and the session
    // binding stay where they were, so the hold itself is not re-dated by a rename.
    public bool Reattribute(string alias, string vendor)
    {
        if (ClaimSessionId is null)
        {
            return false;
        }

        var nextAlias = NormalizeIdentity(alias);
        var nextVendor = NormalizeIdentity(vendor);

        if (string.Equals(ClaimedByAlias, nextAlias, StringComparison.Ordinal) &&
            string.Equals(ClaimedByVendor, nextVendor, StringComparison.Ordinal))
        {
            return false;
        }

        ClaimedByAlias = nextAlias;
        ClaimedByVendor = nextVendor;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    public void AppendLog(string note, PlanningLogSource source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(note);

        Body = PlanningLog.Append(Body, note, source: source);
        UpdatedAt = DateTime.UtcNow;
    }

    public void Touch() => UpdatedAt = DateTime.UtcNow;

    public string LastLogLine => PlanningLog.Parse(Body).LastOrDefault()?.Text ?? string.Empty;

    public void SetPriority(FeaturePriority priority)
    {
        Priority = priority;
        UpdatedAt = DateTime.UtcNow;
    }

    public bool SetCodePin(string? branch, string? worktreePath, PlanningLogSource source)
    {
        var pinnedBranch = NormalizePin(branch);
        var pinnedWorktreePath = NormalizePin(worktreePath);

        if (string.Equals(PinnedBranch, pinnedBranch, StringComparison.Ordinal) &&
            string.Equals(PinnedWorktreePath, pinnedWorktreePath, StringComparison.Ordinal))
        {
            return false;
        }

        PinnedBranch = pinnedBranch;
        PinnedWorktreePath = pinnedWorktreePath;
        AppendLog(PinChangedNote(pinnedBranch, pinnedWorktreePath), source);
        return true;
    }

    public bool RemapCodePin(string previousWorktreePath, string relocatedWorktreePath, PlanningLogSource source)
    {
        if (!string.Equals(PinnedWorktreePath, previousWorktreePath, StringComparison.Ordinal) ||
            string.Equals(PinnedWorktreePath, relocatedWorktreePath, StringComparison.Ordinal))
        {
            return false;
        }

        PinnedWorktreePath = relocatedWorktreePath;
        AppendLog(
            $"code pin moved with project root: '{previousWorktreePath}' → '{relocatedWorktreePath}'",
            source);
        return true;
    }

    private static string? NormalizePin(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public bool SetLane(string? lane)
    {
        var normalized = NormalizePin(lane);

        if (normalized is not null && normalized.Length > PlanningLane.MaxNameLength)
        {
            throw new ArgumentException(
                $"Lane '{normalized}' exceeds the {PlanningLane.MaxNameLength} character cap.");
        }

        if (string.Equals(Lane, normalized, StringComparison.Ordinal))
        {
            return false;
        }

        Lane = normalized;
        return true;
    }

    // EpicOrder only means something inside one epic: clearing the epic or moving to another one
    // drops the stored order back to the fallback, so an order can never outlive its membership.
    public bool SetEpic(Guid? epicId)
    {
        if (EpicId == epicId)
        {
            return false;
        }

        EpicId = epicId;
        EpicOrder = null;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    public bool SetEpicOrder(int? order)
    {
        if (EpicOrder == order)
        {
            return false;
        }

        EpicOrder = order;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    public bool SetCodeSurfaces(string? surfacesJson, PlanningLogSource? source = null)
    {
        if (string.Equals(CodeSurfaces, surfacesJson, StringComparison.Ordinal))
        {
            return false;
        }

        CodeSurfaces = surfacesJson;

        if (source is { } logSource)
        {
            AppendLog(
                string.IsNullOrWhiteSpace(surfacesJson) ? "code surfaces cleared" : "code surfaces set",
                logSource);
        }

        return true;
    }

    // The estimate is columns plus provenance, never body content: the log line records the
    // old → new pair so the re-estimate trail survives without a history entity.
    public bool SetEstimate(
        double? hours, string? size, string? bucket, string estimatedBy, PlanningLogSource source)
    {
        var nextHours = EstimateVocabulary.ValidateHours(hours);
        var nextSize = EstimateVocabulary.NormalizeSize(size);
        var nextBucket = EstimateVocabulary.NormalizeBucket(bucket);
        var author = EstimateVocabulary.NormalizeEstimatedBy(estimatedBy);

        if (nextHours == EstimateHours &&
            string.Equals(nextSize, EstimateSize, StringComparison.Ordinal) &&
            string.Equals(nextBucket, EstimateBucket, StringComparison.Ordinal) &&
            string.Equals(author, EstimatedBy, StringComparison.Ordinal))
        {
            return false;
        }

        var from = EstimateVocabulary.Summarize(EstimateHours, EstimateSize, EstimateBucket);
        var to = EstimateVocabulary.Summarize(nextHours, nextSize, nextBucket);

        EstimateHours = nextHours;
        EstimateSize = nextSize;
        EstimateBucket = nextBucket;
        EstimatedBy = author;
        EstimatedAt = EstimateVocabulary.IsEmpty(nextHours, nextSize, nextBucket) ? null : DateTime.UtcNow;

        AppendLog(EstimateChangeNote.For(from, to, author), source);
        return true;
    }

    // Import restores the columns verbatim — no vocabulary validation, no log line: the mirror
    // is a projection of an already-validated board, and an estimate stamp with sub-second
    // precision must not read as a change once the frontmatter truncated it to seconds.
    public bool RestoreEstimate(
        double? hours, string? size, string? bucket, DateTime? at, string? by)
    {
        if (hours == EstimateHours &&
            string.Equals(size, EstimateSize, StringComparison.Ordinal) &&
            string.Equals(bucket, EstimateBucket, StringComparison.Ordinal) &&
            SameSecond(at, EstimatedAt) &&
            string.Equals(by, EstimatedBy, StringComparison.Ordinal))
        {
            return false;
        }

        EstimateHours = hours;
        EstimateSize = size;
        EstimateBucket = bucket;
        EstimatedAt = at;
        EstimatedBy = by;
        return true;
    }

    internal static bool SameSecond(DateTime? left, DateTime? right) =>
        left?.Ticks / TimeSpan.TicksPerSecond == right?.Ticks / TimeSpan.TicksPerSecond;

    private static string PinChangedNote(string? branch, string? worktreePath)
    {
        if (branch is null && worktreePath is null)
        {
            return "code pin cleared";
        }

        var parts = new List<string>(2);
        if (branch is not null)
        {
            parts.Add($"branch '{branch}'");
        }

        if (worktreePath is not null)
        {
            parts.Add($"worktree '{worktreePath}'");
        }

        return $"code pin set: {string.Join(", ", parts)}";
    }

    public void SetQueuePosition(int position)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(position, 1);
        QueuePosition = position;
    }

    public void AddBlockedBy(PlanningFeature blocker)
    {
        ArgumentNullException.ThrowIfNull(blocker);

        if (blocker.Id == Id)
        {
            throw new ArgumentException("A feature cannot be blocked by itself.");
        }

        if (blocker.ProjectId != ProjectId)
        {
            throw new ArgumentException(
                $"Feature '{blocker.Slug}' belongs to another project; dependencies stay within one project.");
        }

        if (BlockedBy.Any(d => d.BlockedByFeatureId == blocker.Id))
        {
            return;
        }

        BlockedBy.Add(PlanningFeatureDependency.Create(Id, blocker.Id));
    }

    public void RemoveBlockedBy(PlanningFeature blocker)
    {
        ArgumentNullException.ThrowIfNull(blocker);

        var link = BlockedBy.FirstOrDefault(d => d.BlockedByFeatureId == blocker.Id);
        if (link is not null)
        {
            BlockedBy.Remove(link);
        }
    }

    public IReadOnlyList<PlanningFeature> GetBlocks(IEnumerable<PlanningFeature> projectFeatures)
    {
        ArgumentNullException.ThrowIfNull(projectFeatures);

        return projectFeatures
            .Where(f => f.BlockedBy.Any(d => d.BlockedByFeatureId == Id))
            .ToList();
    }

    private static string NormalizeIdentity(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Claim identity must not be empty.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length > AgentSession.MaxIdentityLength)
        {
            throw new ArgumentException(
                $"Claim identity '{trimmed}' exceeds the {AgentSession.MaxIdentityLength} character cap.");
        }

        return trimmed;
    }
}

using System.Globalization;
using System.Text.RegularExpressions;
using Overmind.Core;
using Overmind.Core.Planning;
using Overmind.Host.Api.Contracts;
using Overmind.Infrastructure.Planning;

namespace Overmind.Host.Api.Mapping;

public static class PlanningMapper
{
    private static readonly Regex FeatureNumberPattern = new(@"^([0-9]+[a-z]?)(?:-|$)", RegexOptions.Compiled);

    public static PlanningFeatureBoardItem ToBoardItem(
        PlanningFeature feature, bool isBlocked, EstimateSizeTable sizes,
        AgentSessionLiveness? claimState = null,
        LaneHolderResponse? laneHolder = null, IReadOnlyList<FeatureOverlapRow>? overlaps = null,
        int openDirectiveCount = 0,
        IReadOnlyDictionary<Guid, string>? epicNames = null)
    {
        var artifacts = feature.Artifacts;
        var estimate = EstimateColumnsOf(
            feature.EstimateHours, feature.EstimateSize, feature.EstimateBucket,
            feature.EstimatedAt, feature.EstimatedBy, sizes);

        return new PlanningFeatureBoardItem(
            feature.Slug,
            feature.Title,
            feature.Status,
            feature.Priority,
            feature.Version,
            ArtifactStatus(artifacts, PlanningArtifactKind.Spec),
            ArtifactStatus(artifacts, PlanningArtifactKind.Plan),
            TaskTotal(artifacts),
            TaskDone(artifacts),
            TaskCounts(artifacts),
            feature.CreatedAt,
            feature.UpdatedAt,
            isBlocked,
            feature.QueuePosition,
            feature.ClaimedByAlias,
            feature.ClaimedByVendor,
            feature.ClaimedAt,
            feature.ClaimSessionId is null ? null : claimState,
            feature.ClaimedByHuman,
            CeremonyPhasePlanner.DeriveLabel(
                feature.Status,
                ArtifactStatus(artifacts, PlanningArtifactKind.Spec),
                ArtifactStatus(artifacts, PlanningArtifactKind.Plan),
                TaskTotal(artifacts),
                TaskDone(artifacts),
                ArtifactStatus(artifacts, PlanningArtifactKind.Result)),
            CeremonyPhasePlanner.BriefExcerpt(feature.Body),
            openDirectiveCount,
            feature.Lane,
            laneHolder ?? LaneHolderOf(feature, claimState),
            Overlaps(overlaps),
            estimate.Hours, estimate.Size, estimate.Bucket,
            estimate.At, estimate.By, estimate.Band,
            feature.EpicId,
            EpicNameOf(feature, epicNames),
            feature.EpicOrder);
    }

    public static PlanningQueueItem ToQueueItem(
        PlanningFeature feature, IReadOnlyDictionary<Guid, PlanningFeature> projectFeatures,
        EstimateSizeTable sizes,
        AgentSessionLiveness? claimState = null, LaneHolderResponse? laneHolder = null,
        IReadOnlyList<FeatureOverlapRow>? overlaps = null,
        int openDirectiveCount = 0,
        PlanningMaterializationLag? lag = null,
        string? laneBoundAlias = null,
        IReadOnlyDictionary<Guid, string>? epicNames = null)
    {
        var blockers = OpenBlockerSlugs(feature, projectFeatures);
        var artifacts = feature.Artifacts;
        var estimate = EstimateColumnsOf(
            feature.EstimateHours, feature.EstimateSize, feature.EstimateBucket,
            feature.EstimatedAt, feature.EstimatedBy, sizes);

        return new PlanningQueueItem(
            feature.Slug,
            FeatureNumber(feature.Slug),
            feature.Title,
            feature.Priority,
            feature.Status,
            feature.QueuePosition,
            ArtifactStatus(artifacts, PlanningArtifactKind.Spec),
            ArtifactStatus(artifacts, PlanningArtifactKind.Plan),
            TaskDone(artifacts),
            TaskTotal(artifacts),
            TaskCounts(artifacts),
            Readiness(feature),
            blockers,
            blockers.Length > 0,
            feature.ClaimedByAlias,
            feature.ClaimedByVendor,
            feature.ClaimedAt,
            feature.ClaimSessionId is null ? null : claimState,
            feature.ClaimedByHuman,
            CeremonyPhasePlanner.DeriveLabel(
                feature.Status,
                ArtifactStatus(artifacts, PlanningArtifactKind.Spec),
                ArtifactStatus(artifacts, PlanningArtifactKind.Plan),
                TaskTotal(artifacts),
                TaskDone(artifacts),
                ArtifactStatus(artifacts, PlanningArtifactKind.Result)),
            CeremonyPhasePlanner.BriefExcerpt(feature.Body),
            openDirectiveCount,
            feature.CreatedAt,
            feature.UpdatedAt,
            feature.Lane,
            laneHolder ?? LaneHolderOf(feature, claimState),
            laneBoundAlias,
            Overlaps(overlaps),
            lag?.PendingMutations ?? 0,
            lag?.LastAttemptAt,
            lag?.LastSuccessAt,
            lag?.Stale ?? false,
            IndependentTasks(artifacts),
            estimate.Hours, estimate.Size, estimate.Bucket,
            estimate.At, estimate.By, estimate.Band,
            feature.EpicId,
            EpicNameOf(feature, epicNames),
            feature.EpicOrder);
    }

    // SQLite hands back Unspecified kind — the projection pins UTC so no client guesses a zone.
    // Band stays null while the row carries no estimate: the resolver's unestimated shape would
    // only be noise, and omitted keys keep those rows byte-for-byte the pre-275 payload.
    public readonly record struct EstimateColumns(
        double? Hours, string? Size, string? Bucket, DateTime? At, string? By, EstimateBandEntry? Band);

    public static EstimateColumns EstimateColumnsOf(
            double? hours, string? size, string? bucket, DateTime? estimatedAt, string? estimatedBy,
            EstimateSizeTable sizes)
    {
        var hasEstimate = !EstimateVocabulary.IsEmpty(hours, size, bucket);

        return new EstimateColumns(
            hours,
            size,
            bucket,
            estimatedAt is { } stamp ? DateTime.SpecifyKind(stamp, DateTimeKind.Utc) : null,
            estimatedBy,
            hasEstimate ? BandOf(EstimateResolver.Resolve(hours, size, bucket, sizes)) : null);
    }

    private static EstimateBandEntry? BandOf(EstimateBand band) =>
        band.Basis == EstimateBandBasis.Unestimated
            ? null
            : new EstimateBandEntry(band.MinHours, band.MaxHours, band.TypicalHours, band.Basis);

    // Issuable independent work only: todo or in-progress tasks the bypass can actually serve.
    private static int IndependentTasks(IReadOnlyList<PlanningArtifact> artifacts) =>
        artifacts.Count(a =>
            a.Kind == PlanningArtifactKind.Task &&
            a.Independent &&
            a.Status is PlanningArtifactStatus.Todo or PlanningArtifactStatus.InProgress);

    public static OpenDirectiveResponse[] ToOpenDirectives(
        IEnumerable<PlanningDirective> directives) =>
        [.. directives.Select(d => new OpenDirectiveResponse(
            d.Id, d.Text, d.AuthorAlias, d.AuthorVendor, d.CreatedAt, d.Acked))];

    private static PotentialOverlap[] Overlaps(IReadOnlyList<FeatureOverlapRow>? rows) =>
        rows is null || rows.Count == 0
            ? []
            : [.. rows.Select(r => new PotentialOverlap(
                r.WithFeatureSlug,
                [.. r.SharedGlobs],
                [.. r.Matches.Select(m => new PotentialOverlapMatch(
                    m.Pattern, m.PartnerPattern, m.Kind))]))];

    private static CodeSurfaceFeatureRow ToSurfaceRow(PlanningFeature feature) =>
        new(feature.Id, feature.Slug, feature.Status, feature.ClaimSessionId, feature.CodeSurfaces);

    public static IReadOnlyDictionary<string, LaneHolderResponse> LaneHoldersByLane(
        IEnumerable<PlanningFeature> features,
        IReadOnlyDictionary<Guid, AgentSessionLiveness> claimLiveness) =>
        features
            .Where(f => f.Lane is not null &&
                        f.ClaimSessionId is not null &&
                        f.ClaimedByAlias is not null &&
                        claimLiveness.GetValueOrDefault(f.Id) == AgentSessionLiveness.Alive)
            .GroupBy(f => f.Lane!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(f => f.ClaimedAt)
                    .Select(f => new LaneHolderResponse(
                        f.ClaimedByAlias!, f.ClaimedByVendor!, AgentSessionLiveness.Alive))
                    .First(),
                StringComparer.OrdinalIgnoreCase);

    private static LaneHolderResponse? LaneHolderOf(PlanningFeature feature, AgentSessionLiveness? claimState) =>
        claimState == AgentSessionLiveness.Alive && feature.ClaimedByAlias is not null
            ? new LaneHolderResponse(feature.ClaimedByAlias, feature.ClaimedByVendor!, claimState.Value)
            : null;

    private static string? EpicNameOf(
        PlanningFeature feature, IReadOnlyDictionary<Guid, string>? epicNames) =>
        feature.EpicId is { } epicId ? epicNames?.GetValueOrDefault(epicId) : null;

    public static PlanningEpicCountsResponse ToEpicCounts(EpicRollupCounts counts) =>
        new(counts.Draft, counts.Ready, counts.InProgress, counts.Review, counts.Done, counts.AwaitingHuman);

    public static PlanningEpicGroupResponse[] ToEpicGroups(IEnumerable<EpicGroup> groups) =>
        [.. groups.Select(g => new PlanningEpicGroupResponse(
            g.EpicId, g.Name, g.Archived, ToEpicCounts(g.Counts)))];

    public static IReadOnlyDictionary<Guid, string> EpicNamesByEpicId(
        IEnumerable<PlanningEpic> epics) =>
        epics.ToDictionary(e => e.Id, e => e.Name);

    public static int Readiness(PlanningFeature feature) =>
        (ArtifactStatus(feature.Artifacts, PlanningArtifactKind.Spec) == PlanningArtifactStatus.Validated ? 1 : 0) +
        (ArtifactStatus(feature.Artifacts, PlanningArtifactKind.Plan) == PlanningArtifactStatus.Validated ? 1 : 0) +
        (TaskTotal(feature.Artifacts) > 0 ? 1 : 0);

    public static string? FeatureNumber(string slug)
    {
        var match = FeatureNumberPattern.Match(slug);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static string[] OpenBlockerSlugs(
        PlanningFeature feature, IReadOnlyDictionary<Guid, PlanningFeature> projectFeatures) =>
        [.. feature.BlockedBy
            .Select(link => projectFeatures.TryGetValue(link.BlockedByFeatureId, out var blocker) ? blocker : null)
            .Where(b => b is not null && !FeatureDependencyEntry.IsClosed(b!.Status))
            .Select(b => b!.Slug)
            .OrderBy(s => s, StringComparer.Ordinal)];

    private static PlanningArtifactStatus? ArtifactStatus(
        IReadOnlyCollection<PlanningArtifact> artifacts, PlanningArtifactKind kind) =>
        artifacts.FirstOrDefault(a => a.Kind == kind)?.Status;

    private static int TaskTotal(IReadOnlyCollection<PlanningArtifact> artifacts) =>
        artifacts.Count(a => a.Kind == PlanningArtifactKind.Task);

    private static int TaskDone(IReadOnlyCollection<PlanningArtifact> artifacts) =>
        artifacts.Count(a => a.Kind == PlanningArtifactKind.Task && a.Status == PlanningArtifactStatus.Done);

    private static PlanningTaskCounts TaskCounts(IReadOnlyCollection<PlanningArtifact> artifacts)
    {
        var statuses = artifacts
            .Where(a => a.Kind == PlanningArtifactKind.Task)
            .Select(a => a.Status)
            .ToList();

        return new(
            statuses.Count(s => s == PlanningArtifactStatus.Todo),
            statuses.Count(s => s == PlanningArtifactStatus.InProgress),
            statuses.Count(s => s == PlanningArtifactStatus.Review),
            statuses.Count(s => s == PlanningArtifactStatus.Done),
            statuses.Count(s => s == PlanningArtifactStatus.Blocked));
    }

    public static bool HasOpenBlocker(
        PlanningFeature feature, IReadOnlyDictionary<Guid, PlanningFeature> projectFeatures) =>
        feature.BlockedBy.Any(link =>
            projectFeatures.TryGetValue(link.BlockedByFeatureId, out var blocker) &&
            !FeatureDependencyEntry.IsClosed(blocker.Status));

    public static WaveSnapshotResponse ToWaveSnapshotResponse(WaveSnapshotData snapshot, EstimateSizeTable sizes)
    {
        var graph = snapshot.QueueFeatures.ToDictionary(f => f.Id);
        var laneHolders = LaneHoldersByLane(snapshot.QueueFeatures, snapshot.ClaimLiveness);
        var overlaps = CodeSurfaceOverlapProjection.Compute([.. snapshot.QueueFeatures.Select(ToSurfaceRow)]);

        return new WaveSnapshotResponse(
            snapshot.ProjectId,
            snapshot.GeneratedAt,
            [.. snapshot.CoordinationTags],
            [.. snapshot.QueueFeatures.Select(f =>
                ToQueueItem(
                    f, graph, sizes, snapshot.ClaimLiveness.GetValueOrDefault(f.Id),
                    laneHolders.GetValueOrDefault(f.Lane ?? string.Empty),
                    overlaps.GetValueOrDefault(f.Id),
                    snapshot.OpenDirectiveCounts.GetValueOrDefault(f.Id),
                    laneBoundAlias: snapshot.LaneBoundAliases.GetValueOrDefault(f.Lane ?? string.Empty)))],
            [.. snapshot.QueueFeatures
                .Where(f => f.ClaimSessionId is not null)
                .Select(f => ToSnapshotClaim(f, snapshot.ClaimLiveness.GetValueOrDefault(f.Id)))],
            [.. snapshot.InFlightFeatures.Select(f =>
                new WaveSnapshotCodeLocation(f.Slug, f.PinnedBranch, f.PinnedWorktreePath))],
            [.. snapshot.QueueFeatures
                .Select(f => (Slug: f.Slug, Open: OpenBlockerSlugs(f, graph)))
                .Where(row => row.Open.Length > 0)
                .Select(row => new WaveSnapshotBlockers(row.Slug, row.Open))],
            [.. snapshot.CoordinationEntries.Select(ToSnapshotEntry)]);
    }

    private static WaveSnapshotClaim ToSnapshotClaim(PlanningFeature feature, AgentSessionLiveness claimState) =>
        new(
            feature.Slug,
            feature.ClaimedByAlias!,
            feature.ClaimedByVendor!,
            feature.ClaimedAt!.Value,
            claimState,
            feature.ClaimedByHuman,
            feature.UpdatedAt,
            feature.QueuePosition,
            feature.Priority,
            feature.Status);

    private static WaveSnapshotEntry ToSnapshotEntry(ContextEntry entry) =>
        new(
            entry.Id,
            entry.Type,
            entry.Title,
            [.. entry.EntryTags
                .Where(t => t.Tag is not null)
                .Select(t => t.Tag!.Name)
                .OrderBy(name => name, StringComparer.Ordinal)],
            Clip(entry.Content),
            entry.UpdatedAt);

    private static string Clip(string content)
    {
        const int cap = 200;
        var flattened = string.Join(' ', content
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0));

        var info = new StringInfo(flattened);
        return info.LengthInTextElements <= cap
            ? flattened
            : info.SubstringByTextElements(0, cap) + "…";
    }

    public static PlanningFeatureResponse ToFeatureResponse(
        PlanningFeature feature, FeatureDependencies dependencies, EstimateSizeTable sizes,
        IReadOnlyDictionary<int, TaskBlockedState>? blockedStates = null,
        AgentSessionLiveness? claimState = null,
        string[]? codeSurfaces = null,
        IReadOnlyList<FeatureOverlapRow>? overlaps = null,
        IReadOnlyList<PlanningDirective>? openDirectives = null,
        IReadOnlyDictionary<Guid, string>? epicNames = null)
    {
        var estimate = EstimateColumnsOf(
            feature.EstimateHours, feature.EstimateSize, feature.EstimateBucket,
            feature.EstimatedAt, feature.EstimatedBy, sizes);

        return new PlanningFeatureResponse(
            feature.Slug,
            feature.Title,
            feature.Body,
            feature.Status,
            feature.Priority,
            feature.Version,
            feature.CreatedAt,
            feature.UpdatedAt,
            feature.Artifacts
                .OrderBy(a => a.Kind)
                .ThenBy(a => a.Order)
                .Select(a => ToArtifactResponse(a, sizes, blockedStates))
                .ToArray(),
            dependencies.BlockedBy.Any(entry => !entry.Closed),
            [.. dependencies.BlockedBy.Select(ToDependencyEntryResponse)],
            [.. dependencies.Blocks.Select(ToDependencyEntryResponse)],
            feature.ClaimedByAlias,
            feature.ClaimedByVendor,
            feature.ClaimedAt,
            feature.ClaimSessionId is null ? null : claimState,
            feature.ClaimedByHuman,
            feature.PinnedBranch,
            feature.PinnedWorktreePath,
            feature.Lane,
            codeSurfaces ?? CodeSurfacesJson.Deserialize(feature.CodeSurfaces).ToArray(),
            Overlaps(overlaps),
            ToOpenDirectives(openDirectives ?? []),
            EstimateHours: estimate.Hours,
            EstimateSize: estimate.Size,
            EstimateBucket: estimate.Bucket,
            EstimatedAt: estimate.At,
            EstimatedBy: estimate.By,
            EstimateBand: estimate.Band,
            EpicId: feature.EpicId,
            EpicName: EpicNameOf(feature, epicNames),
            EpicOrder: feature.EpicOrder);
    }

    public static PlanningFeatureRosterResponse ToFeatureRosterResponse(
        PlanningFeature feature, FeatureDependencies dependencies, EstimateSizeTable sizes,
        IReadOnlyDictionary<int, TaskBlockedState>? blockedStates = null,
        AgentSessionLiveness? claimState = null,
        string[]? codeSurfaces = null,
        IReadOnlyList<FeatureOverlapRow>? overlaps = null,
        int openDirectiveCount = 0,
        IReadOnlyDictionary<Guid, string>? epicNames = null)
    {
        var estimate = EstimateColumnsOf(
            feature.EstimateHours, feature.EstimateSize, feature.EstimateBucket,
            feature.EstimatedAt, feature.EstimatedBy, sizes);

        return new PlanningFeatureRosterResponse(
            feature.Slug,
            feature.Title,
            feature.Body,
            feature.Status,
            feature.Priority,
            feature.Version,
            feature.CreatedAt,
            feature.UpdatedAt,
            feature.Artifacts
                .OrderBy(a => a.Kind)
                .ThenBy(a => a.Order)
                .Select(a => ToRosterItem(a, sizes, blockedStates))
                .ToArray(),
            dependencies.BlockedBy.Any(entry => !entry.Closed),
            [.. dependencies.BlockedBy.Select(ToDependencyEntryResponse)],
            [.. dependencies.Blocks.Select(ToDependencyEntryResponse)],
            feature.ClaimedByAlias,
            feature.ClaimedByVendor,
            feature.ClaimedAt,
            feature.ClaimSessionId is null ? null : claimState,
            feature.ClaimedByHuman,
            feature.PinnedBranch,
            feature.PinnedWorktreePath,
            openDirectiveCount,
            feature.Lane,
            codeSurfaces ?? CodeSurfacesJson.Deserialize(feature.CodeSurfaces).ToArray(),
            Overlaps(overlaps),
            EstimateHours: estimate.Hours,
            EstimateSize: estimate.Size,
            EstimateBucket: estimate.Bucket,
            EstimatedAt: estimate.At,
            EstimatedBy: estimate.By,
            EstimateBand: estimate.Band,
            EpicId: feature.EpicId,
            EpicName: EpicNameOf(feature, epicNames),
            EpicOrder: feature.EpicOrder);
    }

    public static PlanningFeatureDependenciesResponse ToDependenciesResponse(FeatureDependencies dependencies)
    {
        return new PlanningFeatureDependenciesResponse(
            dependencies.Slug,
            [.. dependencies.BlockedBy.Select(ToDependencyEntryResponse)],
            [.. dependencies.Blocks.Select(ToDependencyEntryResponse)]);
    }

    private static PlanningFeatureDependencyEntryResponse ToDependencyEntryResponse(
        FeatureDependencyEntry entry) =>
        new(entry.Slug, entry.Status, entry.Closed);

    public static PlanningArtifactRosterItemResponse ToRosterItem(
        PlanningArtifact artifact, EstimateSizeTable sizes,
        IReadOnlyDictionary<int, TaskBlockedState>? blockedStates = null)
    {
        var pointers = Pointers(artifact);
        var estimate = EstimateColumnsOf(
            artifact.EstimateHours, artifact.EstimateSize, artifact.EstimateBucket,
            artifact.EstimatedAt, artifact.EstimatedBy, sizes);
        if (artifact.Kind != PlanningArtifactKind.Task)
        {
            return new(
                artifact.Id, artifact.Kind, artifact.Status,
                artifact.Version, artifact.Order, artifact.UpdatedAt,
                Pointers: pointers);
        }

        var (blocked, blockedBy) = BlockedView(artifact, blockedStates);
        var items = PlanningSections.ParseAcceptanceCriteria(artifact.Body);
        return new(
            artifact.Id, artifact.Kind, artifact.Status,
            artifact.Version, artifact.Order, artifact.UpdatedAt,
            artifact.Review,
            items.Count(i => i.Checked == true),
            items.Count,
            artifact.Brief,
            blocked,
            blockedBy,
            artifact.Independent ? true : null,
            pointers,
            estimate.Hours, estimate.Size, estimate.Bucket,
            estimate.At, estimate.By, estimate.Band);
    }

    public static PlanningArtifactResponse ToArtifactResponse(
        PlanningArtifact artifact, EstimateSizeTable sizes,
        IReadOnlyDictionary<int, TaskBlockedState>? blockedStates = null)
    {
        var (blocked, blockedBy) = BlockedView(artifact, blockedStates);
        var estimate = EstimateColumnsOf(
            artifact.EstimateHours, artifact.EstimateSize, artifact.EstimateBucket,
            artifact.EstimatedAt, artifact.EstimatedBy, sizes);
        return new PlanningArtifactResponse(
            artifact.Id,
            artifact.Kind,
            artifact.Status,
            artifact.Review,
            artifact.Order,
            artifact.Body,
            artifact.Brief,
            artifact.FrozenAt,
            artifact.Version,
            artifact.CreatedAt,
            artifact.UpdatedAt,
            PlanningLog.Parse(artifact.Body)
                .Select(l => new PlanningLogLineResponse(
                    l.Date?.ToString("yyyy-MM-dd"),
                    l.Text))
                .ToArray(),
            artifact.StatusChanged,
            artifact.FeatureStatusChanged,
            blocked,
            blockedBy,
            Pointers(artifact),
            ValidationProofVoided: artifact.ValidationProofVoided,
            Independent: artifact.Independent ? true : null,
            EstimateHours: estimate.Hours,
            EstimateSize: estimate.Size,
            EstimateBucket: estimate.Bucket,
            EstimatedAt: estimate.At,
            EstimatedBy: estimate.By,
            EstimateBand: estimate.Band);
    }

    private static PlanningArtifactPointerResponse[] Pointers(PlanningArtifact artifact) =>
        [.. PointerMarkerGrammar.Parse(artifact.Body)
            .Select(p => new PlanningArtifactPointerResponse(p.Path, p.Anchor))];

    private static (bool? Blocked, int[]? BlockedBy) BlockedView(
        PlanningArtifact artifact, IReadOnlyDictionary<int, TaskBlockedState>? blockedStates)
    {
        if (artifact.Kind != PlanningArtifactKind.Task ||
            blockedStates is null ||
            !blockedStates.TryGetValue(artifact.Order, out var state) ||
            state.BlockedBy.Count == 0)
        {
            return (null, null);
        }

        return (state.Blocked, [.. state.BlockedBy]);
    }

    public static PlanningArtifactVersionResponse ToVersionResponse(PlanningArtifactVersion version)
    {
        return new PlanningArtifactVersionResponse(version.Version, version.Body, version.CreatedAt);
    }

    public static PlanningArtifactMutationResponse ToMutationResponse(PlanningArtifact artifact)
    {
        return new PlanningArtifactMutationResponse(
            artifact.Id, artifact.Status, artifact.Version, artifact.LastLogLine);
    }

    public static PlanningFeatureMutationResponse ToMutationResponse(PlanningFeature feature)
    {
        return new PlanningFeatureMutationResponse(
            feature.Slug, feature.Status, feature.Version, feature.LastLogLine);
    }

    public static PlanningFeatureImportResponse ToImportResponse(BacklogFeatureImportReport report)
    {
        return new PlanningFeatureImportResponse(
            report.Slug,
            report.Title,
            report.Status,
            report.Created,
            report.ArtifactsCreated,
            report.ArtifactsUpdated,
            [.. report.Notes],
            report.TrackedFiles,
            report.Materialization,
            report.NextStep);
    }

    public static PlanningImportScanResponse ToScanResponse(BacklogFeatureScanReport report)
    {
        return new PlanningImportScanResponse(
            report.Root,
            [.. report.Entries.Select(ToScanEntryResponse)],
            null);
    }

    private static PlanningImportScanEntryResponse ToScanEntryResponse(BacklogFeatureScanEntry entry)
    {
        return new PlanningImportScanEntryResponse(
            entry.Folder,
            entry.Slug,
            entry.Title,
            entry.Status,
            entry.Specs,
            entry.Plans,
            entry.Results,
            entry.Tasks,
            entry.AlreadyImported,
            entry.Error);
    }
}

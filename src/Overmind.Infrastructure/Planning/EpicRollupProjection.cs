using Overmind.Core;

namespace Overmind.Infrastructure.Planning;

public sealed record EpicGroup(
    Guid? EpicId,
    string Name,
    bool Archived,
    EpicRollupCounts Counts);

public static class EpicRollupProjection
{
    public const string UnassignedName = "unassigned";

    public static EpicRollupCounts Counts(IEnumerable<PlanningFeature> features)
    {
        var draft = 0;
        var ready = 0;
        var inProgress = 0;
        var review = 0;
        var done = 0;
        var awaitingHuman = 0;

        foreach (var feature in features)
        {
            switch (feature.Status)
            {
                case PlanningFeatureStatus.Draft:
                    draft++;
                    break;
                case PlanningFeatureStatus.Ready:
                    ready++;
                    break;
                case PlanningFeatureStatus.InProgress:
                    inProgress++;
                    break;
                case PlanningFeatureStatus.Review:
                    review++;
                    break;
                case PlanningFeatureStatus.Done:
                    done++;
                    break;
            }

            if (CeremonyPhasePlanner.DeriveLabel(
                    feature.Status,
                    ArtifactStatus(feature, PlanningArtifactKind.Spec),
                    ArtifactStatus(feature, PlanningArtifactKind.Plan),
                    TaskTotal(feature),
                    TaskDone(feature),
                    ArtifactStatus(feature, PlanningArtifactKind.Result)) == CeremonyPhasePlanner.AwaitingHumanLabel)
            {
                awaitingHuman++;
            }
        }

        return new EpicRollupCounts(draft, ready, inProgress, review, done, awaitingHuman);
    }

    public static IReadOnlyList<EpicGroup> Groups(
        IReadOnlyCollection<PlanningFeature> projectFeatures,
        IReadOnlyList<PlanningEpic> epics)
    {
        if (epics.Count == 0)
        {
            return [];
        }

        var membersByEpic = projectFeatures
            .Where(f => f.EpicId is not null)
            .GroupBy(f => f.EpicId!.Value)
            .ToDictionary(g => g.Key, g => (IReadOnlyCollection<PlanningFeature>)g.ToArray());

        var groups = new List<EpicGroup>();
        foreach (var epic in epics.Where(e => !e.Archived).OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            membersByEpic.TryGetValue(epic.Id, out var members);
            groups.Add(new EpicGroup(epic.Id, epic.Name, false, Counts(members ?? [])));
        }

        foreach (var epic in epics.Where(e => e.Archived && membersByEpic.ContainsKey(e.Id))
                     .OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            groups.Add(new EpicGroup(epic.Id, epic.Name, true, Counts(membersByEpic[epic.Id])));
        }

        var unassigned = projectFeatures.Where(f => f.EpicId is null).ToArray();
        if (unassigned.Length > 0)
        {
            groups.Add(new EpicGroup(null, UnassignedName, false, Counts(unassigned)));
        }

        return groups;
    }

    private static PlanningArtifactStatus? ArtifactStatus(PlanningFeature feature, PlanningArtifactKind kind) =>
        feature.Artifacts.FirstOrDefault(a => a.Kind == kind)?.Status;

    private static int TaskTotal(PlanningFeature feature) =>
        feature.Artifacts.Count(a => a.Kind == PlanningArtifactKind.Task);

    private static int TaskDone(PlanningFeature feature) =>
        feature.Artifacts.Count(a => a.Kind == PlanningArtifactKind.Task && a.Status == PlanningArtifactStatus.Done);
}

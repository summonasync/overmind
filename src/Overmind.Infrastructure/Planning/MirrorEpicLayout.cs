using Overmind.Core;

namespace Overmind.Infrastructure.Planning;

internal sealed class MirrorEpicLayout
{
    public const string UnassignedGroup = "unassigned";

    private const string EpicFallbackSlug = "epic";
    private const int GroupIdSuffixLength = 8;

    public static readonly MirrorEpicLayout Flat = new([], []);

    private readonly Dictionary<Guid, string> _directoryByFeatureId;
    private readonly Dictionary<Guid, string> _nameByFeatureId;

    private MirrorEpicLayout(
        Dictionary<Guid, string> directoryByFeatureId,
        Dictionary<Guid, string> nameByFeatureId)
    {
        _directoryByFeatureId = directoryByFeatureId;
        _nameByFeatureId = nameByFeatureId;
    }

    public string FeatureDirectory(PlanningFeature feature) =>
        _directoryByFeatureId.TryGetValue(feature.Id, out var directory)
            ? directory
            : $"BACKLOG/{feature.Slug}";

    public string? EpicName(PlanningFeature feature) =>
        _nameByFeatureId.TryGetValue(feature.Id, out var name) ? name : null;

    public static MirrorEpicLayout Build(IReadOnlyList<PlanningEpic> epics, IReadOnlyList<PlanningFeature> features)
    {
        if (epics.Count == 0 || features.Count == 0)
        {
            return Flat;
        }

        var epicById = epics.ToDictionary(e => e.Id);
        var assignedByFeatureId = features
            .Where(f => f.EpicId.HasValue && epicById.TryGetValue(f.EpicId.Value, out var assigned) && !assigned.Archived)
            .ToDictionary(f => f.Id, f => epicById[f.EpicId!.Value]);
        var referencedByFeatureId = features
            .Where(f => f.EpicId.HasValue && epicById.ContainsKey(f.EpicId.Value))
            .ToDictionary(f => f.Id, f => epicById[f.EpicId!.Value]);

        var groups = features
            .Where(f => assignedByFeatureId.ContainsKey(f.Id))
            .GroupBy(f => assignedByFeatureId[f.Id])
            .Select(g => new EpicGroup(g.Key, BacklogNaming.MirrorSlug(g.Key.Name, EpicFallbackSlug), g.ToList()))
            .ToList();
        var unassigned = features.Where(f => !assignedByFeatureId.ContainsKey(f.Id)).ToList();

        var renderedNames = groups.Select(g => g.Slug).ToList();
        if (unassigned.Count > 0)
        {
            renderedNames.Add(UnassignedGroup);
        }

        var colliding = renderedNames
            .GroupBy(name => name, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);

        var directoryByFeatureId = new Dictionary<Guid, string>();
        var nameByFeatureId = new Dictionary<Guid, string>();
        foreach (var group in groups)
        {
            var directory = colliding.Contains(group.Slug)
                ? $"{group.Slug}-{group.Epic.Id.ToString("N")[..GroupIdSuffixLength]}"
                : group.Slug;
            foreach (var feature in group.Features)
            {
                directoryByFeatureId[feature.Id] = $"BACKLOG/{directory}/{feature.Slug}";
                nameByFeatureId[feature.Id] = group.Epic.Name;
            }
        }

        foreach (var feature in unassigned)
        {
            directoryByFeatureId[feature.Id] = $"BACKLOG/{UnassignedGroup}/{feature.Slug}";
            if (referencedByFeatureId.TryGetValue(feature.Id, out var archived))
            {
                nameByFeatureId[feature.Id] = archived.Name;
            }
        }

        return new MirrorEpicLayout(directoryByFeatureId, nameByFeatureId);
    }

    private sealed record EpicGroup(PlanningEpic Epic, string Slug, IReadOnlyList<PlanningFeature> Features);
}

using Overmind.Core;

namespace Overmind.Infrastructure.Planning;

public sealed record BacklogArtifactImport(
    PlanningArtifactKind Kind,
    int Order,
    PlanningArtifactStatus Status,
    PlanningReviewLevel Review,
    string Body,
    DateTime? FrozenAt,
    DateTime CreatedAt,
    string SourcePath,
    string SourceSha256,
    int? ReassignedFrom = null,
    IReadOnlyDictionary<string, string>? Preserved = null,
    string? Brief = null,
    IReadOnlyList<string>? DependsOn = null,
    BacklogEstimateImport? Estimate = null);

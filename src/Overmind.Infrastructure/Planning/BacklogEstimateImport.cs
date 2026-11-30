namespace Overmind.Infrastructure.Planning;

public sealed record BacklogEstimateImport(
    double? Hours,
    string? Size,
    string? Bucket,
    DateTime? At,
    string? By);

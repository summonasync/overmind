using Overmind.Core;

namespace Overmind.Infrastructure.Planning;

// One estimate write as it arrives from a door. The wire carries a `setEstimate` flag because
// System.Text.Json binds an absent key and an explicit null identically (measured on net10.0,
// web defaults) — under the flag a null member clears that field and the write stays an
// explicit intent, never a side effect of an unrelated PUT. EstimatedBy is the author the
// write stamps, resolved by the door (session alias, stated name, or the door's fallback).
public sealed record EstimateWrite(double? Hours, string? Size, string? Bucket, string EstimatedBy);

public static class EstimateWrites
{
    // The SUG-2 short-circuit: when the visible estimate does not move, the write is a no-op —
    // no column churn, no log line, even if the caller names a different author. Author is
    // still validated first, so a malformed write 400s regardless of the outcome.
    public static bool Apply(PlanningFeature feature, EstimateWrite write, PlanningLogSource source)
    {
        var (hours, size, bucket) = Normalize(write);

        if (SameOn(feature, hours, size, bucket))
        {
            return false;
        }

        return feature.SetEstimate(hours, size, bucket, write.EstimatedBy, source);
    }

    // A task artifact has no navigation to its feature, so the re-estimate line is composed
    // here: read the old values, mutate the columns, then log old → new on the feature.
    public static bool Apply(
        PlanningArtifact artifact, PlanningFeature feature, EstimateWrite write, PlanningLogSource source)
    {
        var (hours, size, bucket) = Normalize(write);

        if (SameOn(artifact, hours, size, bucket))
        {
            return false;
        }

        var from = EstimateVocabulary.Summarize(
            artifact.EstimateHours, artifact.EstimateSize, artifact.EstimateBucket);
        artifact.SetEstimate(hours, size, bucket, write.EstimatedBy);
        var to = EstimateVocabulary.Summarize(
            artifact.EstimateHours, artifact.EstimateSize, artifact.EstimateBucket);

        feature.AppendLog(EstimateChangeNote.For(from, to, write.EstimatedBy), source);
        return true;
    }

    // The unique-violation retry rebuilds the artifact instance while the first attempt's
    // feature log line survives on the tracked entity — stamping the fresh row columns-only
    // keeps one honest old → new entry instead of two.
    public static void Stamp(PlanningArtifact artifact, EstimateWrite write)
    {
        var (hours, size, bucket) = Normalize(write);
        if (SameOn(artifact, hours, size, bucket))
        {
            return;
        }

        artifact.SetEstimate(hours, size, bucket, write.EstimatedBy);
    }

    // Vocabulary calls are idempotent, so the entity re-normalizing these canonical values is
    // a no-op; this stays the single validation point above the entities (T0 SUG-1).
    private static (double? Hours, string? Size, string? Bucket) Normalize(EstimateWrite write)
    {
        EstimateVocabulary.NormalizeEstimatedBy(write.EstimatedBy);
        return (
            EstimateVocabulary.ValidateHours(write.Hours),
            EstimateVocabulary.NormalizeSize(write.Size),
            EstimateVocabulary.NormalizeBucket(write.Bucket));
    }

    private static bool SameOn(
        PlanningFeature feature, double? hours, string? size, string? bucket) =>
        hours == feature.EstimateHours &&
        string.Equals(size, feature.EstimateSize, StringComparison.Ordinal) &&
        string.Equals(bucket, feature.EstimateBucket, StringComparison.Ordinal);

    private static bool SameOn(
        PlanningArtifact artifact, double? hours, string? size, string? bucket) =>
        hours == artifact.EstimateHours &&
        string.Equals(size, artifact.EstimateSize, StringComparison.Ordinal) &&
        string.Equals(bucket, artifact.EstimateBucket, StringComparison.Ordinal);
}

using System.Collections.Frozen;
using System.Globalization;

namespace Overmind.Core;

public static class EstimateVocabulary
{
    public const double MaxHours = 100_000;
    public const int HoursDecimals = 1;
    public const int MaxSizeLength = 4;
    public const int MaxBucketLength = 32;
    public const int MaxEstimatedByLength = 128;
    public const string NoEstimate = "no estimate";

    public static readonly IReadOnlyList<string> Sizes = ["XS", "S", "M", "L", "XL"];

    public static readonly IReadOnlyList<string> Buckets =
    [
        "crud",
        "ui-std",
        "ui-custom",
        "integration",
        "domain",
        "migration",
        "infra",
        "security",
        "ba-workshop",
        "ba-docs",
        "qa-design",
        "qa-auto",
        "qa-manual",
        "qa-regression",
        "pm"
    ];

    private static readonly FrozenSet<string> KnownSizes = Sizes.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> KnownBuckets = Buckets.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static string? NormalizeSize(string? size)
    {
        var trimmed = Trimmed(size);
        if (trimmed is null)
        {
            return null;
        }

        var upper = trimmed.ToUpperInvariant();
        if (KnownSizes.Contains(upper))
        {
            return upper;
        }

        return upper.StartsWith("XX", StringComparison.Ordinal)
            ? throw PlanningException.InvalidEstimateSize(
                trimmed,
                Sizes,
                "A row bigger than XL is split into several rows; there is no XXL (augur AM-31).")
            : throw PlanningException.InvalidEstimateSize(trimmed, Sizes);
    }

    public static string? NormalizeBucket(string? bucket)
    {
        var trimmed = Trimmed(bucket);
        if (trimmed is null)
        {
            return null;
        }

        var lower = trimmed.ToLowerInvariant();
        return KnownBuckets.Contains(lower)
            ? lower
            : throw PlanningException.InvalidEstimateBucket(trimmed, Buckets);
    }

    public static double? ValidateHours(double? hours)
    {
        if (hours is not { } value)
        {
            return null;
        }

        if (!double.IsFinite(value) || value <= 0 || value > MaxHours)
        {
            throw PlanningException.InvalidEstimateHours(value, MaxHours);
        }

        return Math.Round(value, HoursDecimals) == value
            ? value
            : throw PlanningException.InvalidEstimatePrecision(value, HoursDecimals);
    }

    public static string NormalizeEstimatedBy(string? estimatedBy)
    {
        var trimmed = Trimmed(estimatedBy)
            ?? throw PlanningException.InvalidEstimatedBy("An estimate write names its author.");

        return trimmed.Length > MaxEstimatedByLength
            ? throw PlanningException.InvalidEstimatedBy(
                $"'{trimmed}' exceeds the {MaxEstimatedByLength} character cap.")
            : trimmed;
    }

    public static bool IsEmpty(double? hours, string? size, string? bucket) =>
        hours is null && size is null && bucket is null;

    public static string Summarize(double? hours, string? size, string? bucket)
    {
        if (IsEmpty(hours, size, bucket))
        {
            return NoEstimate;
        }

        var parts = new List<string>(3);
        if (hours is { } value)
        {
            parts.Add($"{value.ToString("0.#", CultureInfo.InvariantCulture)}h");
        }

        if (size is not null)
        {
            parts.Add(size);
        }

        if (bucket is not null)
        {
            parts.Add(bucket);
        }

        return string.Join(" · ", parts);
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

namespace Overmind.Core.Planning;

public sealed record EstimateSizeBand(double Min, double? Typical, double Max);

public sealed class EstimateSizeTable
{
    private readonly Dictionary<string, EstimateSizeBand> _sizes;
    private readonly Dictionary<string, IReadOnlyDictionary<string, double>> _cells;

    public EstimateSizeTable(
        IReadOnlyDictionary<string, EstimateSizeBand> sizes,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> bucketCells)
    {
        _sizes = new Dictionary<string, EstimateSizeBand>(StringComparer.Ordinal);
        foreach (var (size, band) in sizes)
        {
            if (SizeKey(size) is { } key)
            {
                _sizes[key] = band;
            }
        }

        _cells = new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal);
        foreach (var (bucket, row) in bucketCells)
        {
            if (BucketKey(bucket) is not { } bucketKey)
            {
                continue;
            }

            var normalized = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var (size, hours) in row)
            {
                if (SizeKey(size) is { } sizeKey)
                {
                    normalized[sizeKey] = hours;
                }
            }

            _cells[bucketKey] = normalized;
        }
    }

    public IReadOnlyDictionary<string, EstimateSizeBand> Sizes => _sizes;

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> BucketCells => _cells;

    public EstimateSizeBand? Band(string? size) =>
        SizeKey(size) is { } key && _sizes.TryGetValue(key, out var band) ? band : null;

    public double? Cell(string? bucket, string? size) =>
        BucketKey(bucket) is { } bucketKey
        && SizeKey(size) is { } sizeKey
        && _cells.TryGetValue(bucketKey, out var row)
        && row.TryGetValue(sizeKey, out var hours)
            ? hours
            : null;

    public static string? SizeKey(string? size) =>
        string.IsNullOrWhiteSpace(size) ? null : size.Trim().ToUpperInvariant();

    public static string? BucketKey(string? bucket) =>
        string.IsNullOrWhiteSpace(bucket) ? null : bucket.Trim().ToLowerInvariant();
}

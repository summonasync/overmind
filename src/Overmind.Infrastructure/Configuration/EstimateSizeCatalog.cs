using System.Globalization;
using System.Text.Json;
using Overmind.Core;
using Overmind.Core.Planning;

namespace Overmind.Infrastructure.Configuration;

public sealed class EstimateSizeCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static EstimateSizeTable? _defaults;

    private readonly AppSettingsService _settings;

    public EstimateSizeCatalog(AppSettingsService settings)
    {
        _settings = settings;
    }

    public static EstimateSizeTable Defaults => _defaults ??= Parse(DefaultJson);

    public static JsonSerializerOptions SerializerOptions { get; } = JsonOptions;

    public async Task<EstimateSizeTable> LoadAsync(CancellationToken ct)
    {
        var json = await _settings.GetAsync(SettingKeys.EstimateSizeHours, ct);
        if (string.IsNullOrWhiteSpace(json))
        {
            return Defaults;
        }

        try
        {
            return Parse(json);
        }
        catch (JsonException)
        {
            return Defaults;
        }
    }

    public async Task SaveAsync(EstimateSizeTable table, CancellationToken ct)
    {
        Validate(table);

        var payload = new EstimateSizeDocument(
            table.Sizes.ToDictionary(
                pair => pair.Key,
                pair => new SizeBandDto(pair.Value.Min, pair.Value.Typical, pair.Value.Max)),
            table.BucketCells.ToDictionary(
                pair => pair.Key,
                pair => new Dictionary<string, double>(pair.Value, StringComparer.Ordinal)));

        await _settings.SetAsync(
            SettingKeys.EstimateSizeHours,
            JsonSerializer.Serialize(payload, JsonOptions),
            ct);
    }

    public static EstimateSizeTable Parse(string json)
    {
        var document = JsonSerializer.Deserialize<EstimateSizeDocument>(json, JsonOptions)
            ?? throw new InvalidOperationException($"'{SettingKeys.EstimateSizeHours}' holds no size table.");

        var sizes = new Dictionary<string, EstimateSizeBand>(StringComparer.Ordinal);
        foreach (var (size, band) in document.Sizes ?? new Dictionary<string, SizeBandDto>())
        {
            var key = EstimateSizeTable.SizeKey(size)
                ?? throw new InvalidOperationException(
                    $"'{SettingKeys.EstimateSizeHours}' has a size entry with an empty name.");
            sizes[key] = new EstimateSizeBand(band.Min, band.Typical, band.Max);
        }

        var cells = new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal);
        foreach (var (bucket, row) in document.Buckets ?? new Dictionary<string, Dictionary<string, double>>())
        {
            var key = EstimateSizeTable.BucketKey(bucket)
                ?? throw new InvalidOperationException(
                    $"'{SettingKeys.EstimateSizeHours}' has a bucket entry with an empty name.");
            cells[key] = row;
        }

        var table = new EstimateSizeTable(sizes, cells);
        Validate(table);
        return table;
    }

    public static void Validate(EstimateSizeTable table)
    {
        foreach (var size in table.Sizes.Keys.Where(key => !EstimateVocabulary.Sizes.Contains(key)))
        {
            throw new InvalidOperationException(
                $"'{size}' is not a size; the table knows {Format(EstimateVocabulary.Sizes)}.");
        }

        foreach (var size in EstimateVocabulary.Sizes.Where(size => !table.Sizes.ContainsKey(size)))
        {
            throw new InvalidOperationException($"'{SettingKeys.EstimateSizeHours}' is missing size '{size}'.");
        }

        foreach (var (size, band) in table.Sizes)
        {
            if (!double.IsFinite(band.Min) || !double.IsFinite(band.Max))
            {
                throw new InvalidOperationException(
                    $"'{size}' hours must be a real number, got {Number(band.Min)}–{Number(band.Max)}.");
            }

            if (band.Min <= 0 || band.Max <= 0)
            {
                throw new InvalidOperationException(
                    $"'{size}' hours must be greater than 0, got {Number(band.Min)}–{Number(band.Max)}.");
            }

            if (band.Min > band.Max)
            {
                throw new InvalidOperationException(
                    $"'{size}' has min {Number(band.Min)} above its max {Number(band.Max)}.");
            }

            if (band.Typical is { } typical &&
                (!double.IsFinite(typical) || typical < band.Min || typical > band.Max))
            {
                throw new InvalidOperationException(
                    $"'{size}' has typical {Number(typical)} outside its {Number(band.Min)}–{Number(band.Max)} range.");
            }
        }

        foreach (var bucket in table.BucketCells.Keys.Where(key => !EstimateVocabulary.Buckets.Contains(key)))
        {
            throw new InvalidOperationException(
                $"'{bucket}' is not a bucket; the table knows {Format(EstimateVocabulary.Buckets)}.");
        }

        foreach (var (bucket, row) in table.BucketCells)
        {
            foreach (var (size, hours) in row)
            {
                if (!EstimateVocabulary.Sizes.Contains(size))
                {
                    throw new InvalidOperationException(
                        $"bucket '{bucket}' names size '{size}' which the table does not have.");
                }

                if (!double.IsFinite(hours) || hours <= 0)
                {
                    throw new InvalidOperationException(
                        $"bucket '{bucket}' cell '{size}' is {Number(hours)}; an augur cell must be greater than 0.");
                }
            }
        }
    }

    private static string Format(IReadOnlyList<string> values) => string.Join(", ", values);

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private sealed record SizeBandDto(double Min, double? Typical, double Max);

    private sealed record EstimateSizeDocument(
        Dictionary<string, SizeBandDto>? Sizes,
        Dictionary<string, Dictionary<string, double>>? Buckets);

    // Classic hours per size and bucket, verbatim from augur AM-30; editable at runtime
    // through the estimate.sizeHours setting so the numbers stay config, not constants.
    // The XS column is not from AM-30 — augur stops at S. It is that table's own ×2 grid
    // run downward: every XS cell is the bucket's S cell halved, mirroring the XS band
    // (2/4/12) being exactly half the S band (4/8/24).
    private const string DefaultJson = """
        {
          "sizes": {
            "XS": { "min": 2, "typical": 4, "max": 12 },
            "S": { "min": 4, "typical": 8, "max": 24 },
            "M": { "min": 8, "typical": 16, "max": 48 },
            "L": { "min": 16, "typical": 32, "max": 96 },
            "XL": { "min": 32, "typical": 64, "max": 160 }
          },
          "buckets": {
            "crud": { "XS": 4, "S": 8, "M": 16, "L": 32, "XL": 56 },
            "ui-std": { "XS": 4, "S": 8, "M": 16, "L": 32, "XL": 64 },
            "ui-custom": { "XS": 8, "S": 16, "M": 32, "L": 64, "XL": 120 },
            "integration": { "XS": 8, "S": 16, "M": 32, "L": 64, "XL": 120 },
            "domain": { "XS": 12, "S": 24, "M": 48, "L": 96, "XL": 160 },
            "migration": { "XS": 8, "S": 16, "M": 40, "L": 80, "XL": 160 },
            "infra": { "XS": 4, "S": 8, "M": 24, "L": 48, "XL": 96 },
            "security": { "XS": 8, "S": 16, "M": 32, "L": 64, "XL": 120 },
            "ba-workshop": { "XS": 2, "S": 4, "M": 8, "L": 16, "XL": 32 },
            "ba-docs": { "XS": 2, "S": 4, "M": 8, "L": 16, "XL": 32 },
            "qa-design": { "XS": 2, "S": 4, "M": 8, "L": 16, "XL": 32 },
            "qa-auto": { "XS": 4, "S": 8, "M": 16, "L": 32, "XL": 64 },
            "qa-manual": { "XS": 2, "S": 4, "M": 8, "L": 16, "XL": 32 },
            "qa-regression": { "XS": 2, "S": 4, "M": 8, "L": 16, "XL": 32 },
            "pm": { "XS": 2, "S": 4, "M": 8, "L": 16, "XL": 32 }
          }
        }
        """;
}

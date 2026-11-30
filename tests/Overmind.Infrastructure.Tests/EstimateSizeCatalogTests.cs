using System.Text.Json;
using Overmind.Core;
using Overmind.Core.Planning;
using Overmind.Infrastructure.Configuration;
using Shouldly;
using Xunit;

namespace Overmind.Infrastructure.Tests;

public class EstimateSizeCatalogTests : IDisposable
{
    private readonly TempDatabase _temp = new();

    [Fact]
    public async Task LoadAsync_NothingStored_ServesTheAugurTable()
    {
        await using var context = _temp.CreateContext();
        var catalog = new EstimateSizeCatalog(new AppSettingsService(context));

        var table = await catalog.LoadAsync(CancellationToken.None);

        table.Band("XS")!.Min.ShouldBe(2);
        table.Band("XS")!.Max.ShouldBe(12);
        table.Band("XS")!.Typical!.Value.ShouldBe(4);
        table.Band("S")!.Min.ShouldBe(4);
        table.Band("S")!.Max.ShouldBe(24);
        table.Band("M")!.Typical!.Value.ShouldBe(16);
        table.Band("L")!.Max.ShouldBe(96);
        table.Band("XL")!.Typical!.Value.ShouldBe(64);
        table.Cell("domain", "XL").ShouldBe(160);
        table.Cell("migration", "M").ShouldBe(40);
        table.BucketCells.Count.ShouldBe(EstimateVocabulary.Buckets.Count);
    }

    [Theory]
    [InlineData("crud", 4, 8, 16, 32, 56)]
    [InlineData("ui-std", 4, 8, 16, 32, 64)]
    [InlineData("ui-custom", 8, 16, 32, 64, 120)]
    [InlineData("integration", 8, 16, 32, 64, 120)]
    [InlineData("domain", 12, 24, 48, 96, 160)]
    [InlineData("migration", 8, 16, 40, 80, 160)]
    [InlineData("infra", 4, 8, 24, 48, 96)]
    [InlineData("security", 8, 16, 32, 64, 120)]
    [InlineData("ba-workshop", 2, 4, 8, 16, 32)]
    [InlineData("ba-docs", 2, 4, 8, 16, 32)]
    [InlineData("qa-design", 2, 4, 8, 16, 32)]
    [InlineData("qa-auto", 4, 8, 16, 32, 64)]
    [InlineData("qa-manual", 2, 4, 8, 16, 32)]
    [InlineData("qa-regression", 2, 4, 8, 16, 32)]
    [InlineData("pm", 2, 4, 8, 16, 32)]
    public void Defaults_MatchAugurAm30RowByRow(
        string bucket, double xs, double s, double m, double l, double xl)
    {
        EstimateSizeCatalog.Defaults.Cell(bucket, "XS").ShouldBe(xs);
        EstimateSizeCatalog.Defaults.Cell(bucket, "S").ShouldBe(s);
        EstimateSizeCatalog.Defaults.Cell(bucket, "M").ShouldBe(m);
        EstimateSizeCatalog.Defaults.Cell(bucket, "L").ShouldBe(l);
        EstimateSizeCatalog.Defaults.Cell(bucket, "XL").ShouldBe(xl);
    }

    [Theory]
    [InlineData("crud")]
    [InlineData("domain")]
    [InlineData("pm")]
    [InlineData("infra")]
    public void Defaults_XsColumn_IsTheHalfOfSForEveryBucket(string bucket) =>
        EstimateSizeCatalog.Defaults.Cell(bucket, "XS")
            .ShouldBe(EstimateSizeCatalog.Defaults.Cell(bucket, "S")!.Value / 2);

    [Fact]
    public void Defaults_OutOfTheBox_XsOnlyResolvesTheColumn()
    {
        var band = EstimateResolver.Resolve(null, "XS", null, EstimateSizeCatalog.Defaults);

        band.Basis.ShouldBe(EstimateBandBasis.SizeTable);
        band.MinHours.ShouldBe(2);
        band.MaxHours.ShouldBe(12);
        band.TypicalHours.ShouldBe(4);
    }

    [Fact]
    public void Defaults_OutOfTheBox_XsWithBucketIsTheCellNotTheColumn()
    {
        var band = EstimateResolver.Resolve(null, "XS", "ui-custom", EstimateSizeCatalog.Defaults);

        band.Basis.ShouldBe(EstimateBandBasis.BucketCell);
        band.MinHours.ShouldBe(8);
        band.MaxHours.ShouldBe(8);
        band.TypicalHours.ShouldBe(8);
    }

    [Fact]
    public void Defaults_OutOfTheBox_SizeOnlyResolvesTheColumn()
    {
        var band = EstimateResolver.Resolve(null, "M", null, EstimateSizeCatalog.Defaults);

        band.Basis.ShouldBe(EstimateBandBasis.SizeTable);
        band.MinHours.ShouldBe(8);
        band.MaxHours.ShouldBe(48);
        band.TypicalHours.ShouldBe(16);
    }

    [Fact]
    public void Defaults_OutOfTheBox_SizeWithBucketIsTheAm30CellNotTheColumn()
    {
        var band = EstimateResolver.Resolve(null, "M", "ui-custom", EstimateSizeCatalog.Defaults);

        band.Basis.ShouldBe(EstimateBandBasis.BucketCell);
        band.TypicalHours.ShouldBe(32);
    }

    [Fact]
    public async Task LoadAsync_PartialStoredTable_RefusesNamingTheMissingSize()
    {
        await using var context = _temp.CreateContext();
        var settings = new AppSettingsService(context);
        await settings.SetAsync(
            SettingKeys.EstimateSizeHours,
            """
            { "sizes": { "XS": { "min": 2, "typical": 4, "max": 12 },
                         "S": { "min": 4, "typical": 8, "max": 24 },
                         "M": { "min": 8, "typical": 16, "max": 48 },
                         "XL": { "min": 32, "typical": 64, "max": 160 } } }
            """,
            CancellationToken.None);

        var catalog = new EstimateSizeCatalog(settings);
        var ex = await Should.ThrowAsync<InvalidOperationException>(() => catalog.LoadAsync(CancellationToken.None));

        ex.Message.ShouldContain("missing size 'L'");
    }

    [Fact]
    public void Parse_InvertedColumn_RefusesNamingTheSize() =>
        Refuses(
            """
            { "sizes": { "XS": { "min": 2, "max": 12 }, "S": { "min": 4, "max": 24 }, "M": { "min": 48, "max": 8 },
                         "L": { "min": 16, "max": 96 }, "XL": { "min": 32, "max": 160 } },
              "buckets": {} }
            """,
            "'M' has min 48 above its max 8");

    [Fact]
    public void Parse_TypicalOutsideItsColumn_RefusesNamingTheNumber() =>
        Refuses(
            """
            { "sizes": { "XS": { "min": 2, "max": 12 }, "S": { "min": 4, "max": 24 }, "M": { "min": 8, "typical": 64, "max": 48 },
                         "L": { "min": 16, "max": 96 }, "XL": { "min": 32, "max": 160 } },
              "buckets": {} }
            """,
            "'M' has typical 64 outside its 8–48 range");

    [Fact]
    public void Parse_ZeroColumnHours_RefusesBecauseAnEmptyBandIsNotATable() =>
        Refuses(
            """
            { "sizes": { "XS": { "min": 2, "max": 12 }, "S": { "min": 0, "max": 24 }, "M": { "min": 8, "max": 48 },
                         "L": { "min": 16, "max": 96 }, "XL": { "min": 32, "max": 160 } },
              "buckets": {} }
            """,
            "'S' hours must be greater than 0");

    [Fact]
    public void Parse_SizeBeyondXl_RefusesNamingTheForeignKey() =>
        Refuses(
            """
            { "sizes": { "S": { "min": 4, "max": 24 }, "M": { "min": 8, "max": 48 }, "L": { "min": 16, "max": 96 },
                         "XL": { "min": 32, "max": 160 }, "XXL": { "min": 160, "max": 320 } },
              "buckets": {} }
            """,
            "'XXL' is not a size");

    [Fact]
    public void Parse_BucketTypoWithUnderscore_RefusesTheKeyInsteadOfIgnoringIt() =>
        Refuses(
            CompleteSizes + """, "buckets": { "ui_std": { "S": 8 } } }""",
            "'ui_std' is not a bucket");

    [Fact]
    public void Parse_ZeroCell_RefusesBecauseAugurCellsArePositive() =>
        Refuses(
            CompleteSizes + """, "buckets": { "crud": { "M": 0 } } }""",
            "cell 'M' is 0; an augur cell must be greater than 0");

    [Fact]
    public void Parse_CellForASizeTheTableDoesNotHave_RefusesNamingBoth() =>
        Refuses(
            CompleteSizes + """, "buckets": { "crud": { "Q": 8 } } }""",
            "names size 'Q'");

    private const string CompleteSizes =
        """
        { "sizes": { "XS": { "min": 2, "max": 12 }, "S": { "min": 4, "max": 24 }, "M": { "min": 8, "max": 48 },
                     "L": { "min": 16, "max": 96 }, "XL": { "min": 32, "max": 160 } }
        """;

    private static void Refuses(string json, string expectedFragment)
    {
        var ex = Should.Throw<InvalidOperationException>(() => EstimateSizeCatalog.Parse(json));

        ex.Message.ShouldContain(expectedFragment);
    }

    [Fact]
    public void Parse_CorruptJson_IsAJsonExceptionTheLoaderCanCatch() =>
        Should.Throw<JsonException>(() => EstimateSizeCatalog.Parse("{ sizes"));

    [Fact]
    public async Task LoadAsync_CorruptStoredJson_FallsBackToDefaultsLikePricingDoes()
    {
        await using var context = _temp.CreateContext();
        var settings = new AppSettingsService(context);
        await settings.SetAsync(SettingKeys.EstimateSizeHours, "{ not json at all", CancellationToken.None);

        var table = await new EstimateSizeCatalog(settings).LoadAsync(CancellationToken.None);

        table.Band("M")!.Max.ShouldBe(48);
    }

    [Fact]
    public async Task SaveAsync_ThenReload_RoundtripsSizesAndCells()
    {
        var table = new EstimateSizeTable(
            new Dictionary<string, EstimateSizeBand>
            {
                ["XS"] = new(1, 2, 3),
                ["S"] = new(2, 3, 6),
                ["M"] = new(6, null, 12),
                ["L"] = new(12, 24, 48),
                ["XL"] = new(24, 48, 96)
            },
            new Dictionary<string, IReadOnlyDictionary<string, double>>
            {
                ["crud"] = new Dictionary<string, double> { ["XS"] = 1.5, ["S"] = 3, ["M"] = 7, ["L"] = 13, ["XL"] = 31 },
                ["pm"] = new Dictionary<string, double> { ["M"] = 5 }
            });

        await using (var context = _temp.CreateContext())
        {
            await new EstimateSizeCatalog(new AppSettingsService(context)).SaveAsync(
                table, CancellationToken.None);
        }

        await using var verify = _temp.CreateContext();
        var stored = await new EstimateSizeCatalog(new AppSettingsService(verify)).LoadAsync(CancellationToken.None);

        stored.Band("XS")!.Typical!.Value.ShouldBe(2);
        stored.Cell("crud", "XS").ShouldBe(1.5);
        stored.Band("M")!.Typical.ShouldBeNull();
        stored.Band("M")!.Max.ShouldBe(12);
        stored.Cell("crud", "XL").ShouldBe(31);
        stored.Cell("pm", "M").ShouldBe(5);
        stored.BucketCells.Count.ShouldBe(2);
    }

    [Fact]
    public async Task SaveAndLoad_EditedTable_ChangesResolutionOnTheNextReadWithNoRestart()
    {
        await using var context = _temp.CreateContext();
        var settings = new AppSettingsService(context);
        var catalog = new EstimateSizeCatalog(settings);

        var before = EstimateResolver.Resolve(null, "M", null, await catalog.LoadAsync(CancellationToken.None));
        before.MinHours.ShouldBe(8);
        before.TypicalHours.ShouldBe(16);

        var edited = new EstimateSizeTable(
            new Dictionary<string, EstimateSizeBand>
            {
                ["XS"] = new(2, 4, 12),
                ["S"] = new(4, 8, 24),
                ["M"] = new(20, 25, 30),
                ["L"] = new(16, 32, 96),
                ["XL"] = new(32, 64, 160)
            },
            new Dictionary<string, IReadOnlyDictionary<string, double>>());
        await catalog.SaveAsync(edited, CancellationToken.None);

        var reloaded = await new EstimateSizeCatalog(settings).LoadAsync(CancellationToken.None);
        var after = EstimateResolver.Resolve(null, "M", "ui-custom", reloaded);

        after.Basis.ShouldBe(EstimateBandBasis.SizeTable);
        after.MinHours.ShouldBe(20);
        after.TypicalHours.ShouldBe(25);
    }

    [Fact]
    public async Task SaveAsync_InvalidTable_RefusesAndWritesNothing()
    {
        await using var context = _temp.CreateContext();
        var settings = new AppSettingsService(context);
        var catalog = new EstimateSizeCatalog(settings);

        var broken = new EstimateSizeTable(
            new Dictionary<string, EstimateSizeBand> { ["S"] = new(4, 8, 24) },
            new Dictionary<string, IReadOnlyDictionary<string, double>>());

        await Should.ThrowAsync<InvalidOperationException>(
            () => catalog.SaveAsync(broken, CancellationToken.None));

        (await settings.GetAsync(SettingKeys.EstimateSizeHours, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public void SaveAsync_NonFiniteNumbers_RefuseInsteadOfReachingTheJsonWriter()
    {
        var catalog = new EstimateSizeCatalog(
            new AppSettingsService(_temp.CreateContext()));

        foreach (var poison in new[] { double.NaN, double.PositiveInfinity })
        {
            Should.Throw<InvalidOperationException>(() => catalog.SaveAsync(
                BandTable(min: poison), CancellationToken.None));
            Should.Throw<InvalidOperationException>(() => catalog.SaveAsync(
                BandTable(typical: poison), CancellationToken.None));
            Should.Throw<InvalidOperationException>(() => catalog.SaveAsync(
                BandTable(cell: poison), CancellationToken.None));
        }
    }

    private static EstimateSizeTable BandTable(
        double min = 4, double? typical = 8, double max = 24, double cell = 8) =>
        new(
            new Dictionary<string, EstimateSizeBand>
            {
                ["XS"] = new(2, 4, 12),
                ["S"] = new(min, typical, max),
                ["M"] = new(8, 16, 48),
                ["L"] = new(16, 32, 96),
                ["XL"] = new(32, 64, 160)
            },
            new Dictionary<string, IReadOnlyDictionary<string, double>>
            {
                ["crud"] = new Dictionary<string, double> { ["S"] = cell }
            });

    public void Dispose() => _temp.Dispose();
}

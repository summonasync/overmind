using Overmind.Core;
using Overmind.Core.Planning;
using Shouldly;
using Xunit;

namespace Overmind.Core.Tests.Planning;

public class EstimateResolverTests
{
    private static readonly EstimateSizeTable Table = new(
        new Dictionary<string, EstimateSizeBand>
        {
            ["S"] = new(4, 8, 24),
            ["M"] = new(8, 16, 48),
            ["L"] = new(16, null, 96),
            ["XL"] = new(32, 64, 160),
            ["N"] = new(10.25, null, 21)
        },
        new Dictionary<string, IReadOnlyDictionary<string, double>>
        {
            ["crud"] = new Dictionary<string, double> { ["S"] = 8, ["M"] = 16, ["L"] = 32, ["XL"] = 56 },
            ["ui-custom"] = new Dictionary<string, double> { ["S"] = 16, ["M"] = 32, ["L"] = 64, ["XL"] = 120 },
            ["pm"] = new Dictionary<string, double> { ["S"] = 4, ["M"] = 8, ["L"] = 16, ["XL"] = 32 }
        });

    [Theory]
    [InlineData(null, null, null, EstimateBandBasis.Unestimated)]
    [InlineData(null, null, "crud", EstimateBandBasis.Unestimated)]
    [InlineData(null, "  ", "crud", EstimateBandBasis.Unestimated)]
    [InlineData(40.0, null, null, EstimateBandBasis.Hours)]
    [InlineData(40.0, "M", null, EstimateBandBasis.Hours)]
    [InlineData(40.0, null, "crud", EstimateBandBasis.Hours)]
    [InlineData(40.0, "M", "crud", EstimateBandBasis.Hours)]
    [InlineData(null, "M", null, EstimateBandBasis.SizeTable)]
    [InlineData(null, "M", "unknown-bucket", EstimateBandBasis.SizeTable)]
    [InlineData(null, "M", "crud", EstimateBandBasis.BucketCell)]
    [InlineData(null, "Q", "crud", EstimateBandBasis.Unestimated)]
    [InlineData(null, "Q", null, EstimateBandBasis.Unestimated)]
    public void Resolve_Matrix_BasisFollowsHoursThenCellThenColumn(
        double? hours, string? size, string? bucket, EstimateBandBasis expected)
    {
        var band = EstimateResolver.Resolve(hours, size, bucket, Table);

        band.Basis.ShouldBe(expected);
        band.HasBand.ShouldBe(expected != EstimateBandBasis.Unestimated);
    }

    [Fact]
    public void Resolve_HoursPresent_IsTheBandRegardlessOfWhatElseIsStated()
    {
        var band = EstimateResolver.Resolve(27.5, "XL", "domain", Table);

        band.MinHours.ShouldBe(27.5);
        band.MaxHours.ShouldBe(27.5);
        band.TypicalHours.ShouldBe(27.5);
    }

    [Theory]
    [InlineData("S", 4, 8, 24)]
    [InlineData("M", 8, 16, 48)]
    [InlineData("XL", 32, 64, 160)]
    public void Resolve_SizeOnly_TakesColumnBoundsAndTheNamedTypical(string size, double min, double typical, double max)
    {
        var band = EstimateResolver.Resolve(null, size, null, Table);

        band.Basis.ShouldBe(EstimateBandBasis.SizeTable);
        band.MinHours.ShouldBe(min);
        band.MaxHours.ShouldBe(max);
        band.TypicalHours.ShouldBe(typical);
    }

    [Fact]
    public void Resolve_SizeWithoutATypical_FallsBackToTheMidpointOfTheColumn()
    {
        var band = EstimateResolver.Resolve(null, "L", null, Table);

        band.TypicalHours.ShouldBe(56);
    }

    [Theory]
    [InlineData("S", "crud", 8)]
    [InlineData("M", "crud", 16)]
    [InlineData("L", "ui-custom", 64)]
    [InlineData("XL", "ui-custom", 120)]
    [InlineData("XL", "pm", 32)]
    public void Resolve_SizeAndBucket_ResolvesTheSingleCellNotTheColumnRange(string size, string bucket, double cell)
    {
        var band = EstimateResolver.Resolve(null, size, bucket, Table);

        band.Basis.ShouldBe(EstimateBandBasis.BucketCell);
        band.MinHours.ShouldBe(cell);
        band.MaxHours.ShouldBe(cell);
        band.TypicalHours.ShouldBe(cell);
    }

    [Theory]
    [InlineData(" m ", " CRUD ", 16)]
    [InlineData("m", "Ui-Custom", 32)]
    [InlineData("XL", "PM", 32)]
    public void Resolve_CaseAndPadding_ToleratesWhatTheVocabularyNormalizesAway(
        string size, string bucket, double expected)
    {
        EstimateResolver.Resolve(null, size, bucket, Table).TypicalHours.ShouldBe(expected);
    }

    [Fact]
    public void Resolve_UnknownSizeWithHoursStillPresent_WinsOnTheWrittenHours() =>
        EstimateResolver.Resolve(6.0, "XXL", "pm", Table).Basis.ShouldBe(EstimateBandBasis.Hours);

    [Fact]
    public void Resolve_BucketWithoutSize_HasNoCellToReadAndStaysUnestimated()
    {
        var band = EstimateResolver.Resolve(null, null, "ui-custom", Table);

        band.Basis.ShouldBe(EstimateBandBasis.Unestimated);
        band.TypicalHours.ShouldBeNull();
    }

    [Fact]
    public void Resolve_EveryEmittedNumber_SurvivesTheVocabularyPrecisionGate()
    {
        var sizes = new[] { null, "S", "M", "L", "XL", "N" };
        var buckets = new[] { null, "crud", "ui-custom", "pm", "ghost" };

        foreach (var size in sizes)
        {
            foreach (var bucket in buckets)
            {
                var band = EstimateResolver.Resolve(null, size, bucket, Table);

                foreach (var value in new double?[] { band.MinHours, band.MaxHours, band.TypicalHours })
                {
                    if (value is { } hours)
                    {
                        Should.NotThrow(() => EstimateVocabulary.ValidateHours(hours));
                    }
                }
            }
        }
    }

    [Fact]
    public void Resolve_CellWithFalsePrecision_IsQuantizedToOneDecimal()
    {
        var jagged = new EstimateSizeTable(
            new Dictionary<string, EstimateSizeBand> { ["M"] = new(8, null, 48) },
            new Dictionary<string, IReadOnlyDictionary<string, double>>
            {
                ["domain"] = new Dictionary<string, double> { ["M"] = 47.129 }
            });

        var band = EstimateResolver.Resolve(null, "M", "domain", jagged);

        band.TypicalHours.ShouldBe(47.1);
        Should.NotThrow(() => EstimateVocabulary.ValidateHours(band.TypicalHours!.Value));
    }

    [Fact]
    public void Resolve_MidpointOfAnOddColumn_IsQuantizedToo()
    {
        var jagged = new EstimateSizeTable(
            new Dictionary<string, EstimateSizeBand> { ["M"] = new(10, null, 21) },
            new Dictionary<string, IReadOnlyDictionary<string, double>>());

        EstimateResolver.Resolve(null, "M", null, jagged).TypicalHours.ShouldBe(15.5);
    }

    [Fact]
    public void Resolve_EmptyTable_SizeOnlyYieldsNoBand()
    {
        var empty = new EstimateSizeTable(
            new Dictionary<string, EstimateSizeBand>(),
            new Dictionary<string, IReadOnlyDictionary<string, double>>());

        EstimateResolver.Resolve(null, "M", "crud", empty).Basis.ShouldBe(EstimateBandBasis.Unestimated);
        EstimateResolver.Resolve(12.0, "M", "crud", empty).Basis.ShouldBe(EstimateBandBasis.Hours);
    }
}

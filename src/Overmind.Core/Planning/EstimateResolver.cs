namespace Overmind.Core.Planning;

public enum EstimateBandBasis
{
    Unestimated,
    Hours,
    BucketCell,
    SizeTable
}

public readonly record struct EstimateBand(
    double? MinHours,
    double? MaxHours,
    double? TypicalHours,
    EstimateBandBasis Basis)
{
    public static EstimateBand Unestimated { get; } = new(null, null, null, EstimateBandBasis.Unestimated);

    public bool HasBand => MinHours is not null && MaxHours is not null;
}

public static class EstimateResolver
{
    public static EstimateBand Resolve(
        double? hours, string? size, string? bucket, EstimateSizeTable table)
    {
        if (hours is { } written)
        {
            return Flat(written, EstimateBandBasis.Hours);
        }

        if (EstimateSizeTable.SizeKey(size) is null)
        {
            return EstimateBand.Unestimated;
        }

        if (table.Cell(bucket, size) is { } cell)
        {
            return Flat(cell, EstimateBandBasis.BucketCell);
        }

        if (table.Band(size) is not { } band)
        {
            return EstimateBand.Unestimated;
        }

        return new EstimateBand(
            Quantize(band.Min),
            Quantize(band.Max),
            band.Typical is { } typical ? Quantize(typical) : Midpoint(band.Min, band.Max),
            EstimateBandBasis.SizeTable);
    }

    private static EstimateBand Flat(double hours, EstimateBandBasis basis)
    {
        var value = Quantize(hours);
        return new EstimateBand(value, value, value, basis);
    }

    private static double Midpoint(double min, double max) => Quantize((min + max) / 2);

    private static double Quantize(double hours) => Math.Round(hours, EstimateVocabulary.HoursDecimals);
}

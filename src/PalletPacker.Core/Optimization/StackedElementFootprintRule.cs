namespace PalletPacker.Core.Optimization;

/// <summary>
/// Evaluates whether an element's footprint can be supported by the element directly below it.
/// The dimensions supplied here must already reflect the selected pallet direction and element orientation.
/// </summary>
public static class StackedElementFootprintRule
{
    public static bool IsAllowed(
        int upperLengthMm,
        int upperWidthMm,
        int supportLengthMm,
        int supportWidthMm,
        decimal maximumTotalOverhangPercent)
    {
        ValidateDimensions(upperLengthMm, upperWidthMm, supportLengthMm, supportWidthMm);

        var lengthDifferencePercent = DifferencePercent(upperLengthMm, supportLengthMm);
        var widthDifferencePercent = DifferencePercent(upperWidthMm, supportWidthMm);

        // For a non-negative limit, a smaller dimension does not offset overhang on the other axis.
        // A negative limit instead requires the combined signed difference to be negative by that amount.
        var totalDifferencePercent = maximumTotalOverhangPercent < 0
            ? lengthDifferencePercent + widthDifferencePercent
            : Math.Max(0m, lengthDifferencePercent) + Math.Max(0m, widthDifferencePercent);

        return totalDifferencePercent <= maximumTotalOverhangPercent;
    }

    public static decimal GetTotalDifferencePercent(
        int upperLengthMm,
        int upperWidthMm,
        int supportLengthMm,
        int supportWidthMm,
        bool countSmallerDimensionsAsNegative)
    {
        ValidateDimensions(upperLengthMm, upperWidthMm, supportLengthMm, supportWidthMm);

        var lengthDifferencePercent = DifferencePercent(upperLengthMm, supportLengthMm);
        var widthDifferencePercent = DifferencePercent(upperWidthMm, supportWidthMm);

        return countSmallerDimensionsAsNegative
            ? lengthDifferencePercent + widthDifferencePercent
            : Math.Max(0m, lengthDifferencePercent) + Math.Max(0m, widthDifferencePercent);
    }

    private static decimal DifferencePercent(int upperDimensionMm, int supportDimensionMm)
    {
        return (upperDimensionMm - supportDimensionMm) * 100m / supportDimensionMm;
    }

    private static void ValidateDimensions(
        int upperLengthMm,
        int upperWidthMm,
        int supportLengthMm,
        int supportWidthMm)
    {
        if (upperLengthMm <= 0 || upperWidthMm <= 0 || supportLengthMm <= 0 || supportWidthMm <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(upperLengthMm),
                "Element and support footprint dimensions must be positive.");
        }
    }
}

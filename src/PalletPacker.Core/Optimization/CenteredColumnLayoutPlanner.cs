namespace PalletPacker.Core.Optimization;

/// <summary>
/// Calculates a centered row of columns with equal gaps, including equal margins at both ends.
/// The returned offsets are measured from the start of the available pallet axis.
/// </summary>
public static class CenteredColumnLayoutPlanner
{
    public static bool TryPlan(
        IReadOnlyList<int> columnWidthsMm,
        int availableAxisMm,
        int minimumSpacingMm,
        out IReadOnlyList<int> offsetsMm)
    {
        ArgumentNullException.ThrowIfNull(columnWidthsMm);

        if (availableAxisMm <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(availableAxisMm));
        }

        if (minimumSpacingMm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumSpacingMm));
        }

        if (columnWidthsMm.Any(width => width <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(columnWidthsMm), "Column widths must be positive.");
        }

        if (columnWidthsMm.Count == 0)
        {
            offsetsMm = Array.Empty<int>();
            return true;
        }

        var freeSpaceMm = availableAxisMm - columnWidthsMm.Sum();
        if (freeSpaceMm < 0)
        {
            offsetsMm = Array.Empty<int>();
            return false;
        }

        var gapCount = columnWidthsMm.Count + 1;
        var baseGapMm = freeSpaceMm / gapCount;
        if (columnWidthsMm.Count > 1 && baseGapMm < minimumSpacingMm)
        {
            offsetsMm = Array.Empty<int>();
            return false;
        }

        var gaps = Enumerable.Repeat(baseGapMm, gapCount).ToArray();
        var extraMillimetres = freeSpaceMm % gapCount;
        DistributeExtraMillimetresSymmetrically(gaps, extraMillimetres);

        var positions = new int[columnWidthsMm.Count];
        var cursorMm = gaps[0];
        for (var index = 0; index < columnWidthsMm.Count; index++)
        {
            positions[index] = cursorMm;
            cursorMm += columnWidthsMm[index] + gaps[index + 1];
        }

        offsetsMm = positions;
        return true;
    }

    private static void DistributeExtraMillimetresSymmetrically(int[] gaps, int extraMillimetres)
    {
        var left = 0;
        var right = gaps.Length - 1;

        while (extraMillimetres > 0)
        {
            gaps[left]++;
            extraMillimetres--;

            if (extraMillimetres > 0 && right != left)
            {
                gaps[right]++;
                extraMillimetres--;
            }

            left++;
            right--;

            if (left > right)
            {
                left = 0;
                right = gaps.Length - 1;
            }
        }
    }
}

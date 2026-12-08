namespace PalletPacker.Core.Optimization;

/// <summary>
/// Fits a column arrangement to a pallet definition. Columns are distributed symmetrically
/// across the pallet axis perpendicular to their selected direction.
/// </summary>
public sealed class PalletLayoutCandidatePlanner
{
    public PalletLayoutCandidateBuildResult TryCreate(
        PalletLoadCandidate load,
        PalletPlacementDirection direction,
        PalletColumnCandidate columnCandidate,
        PalletOptimizationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(columnCandidate);
        ArgumentNullException.ThrowIfNull(settings);

        if (columnCandidate.Columns.Count == 0 || columnCandidate.ElementCount == 0)
        {
            return PalletLayoutCandidateBuildResult.Failure("A pallet layout must contain at least one element.");
        }

        if (columnCandidate.ElementCount != load.Elements.Count)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                "The column candidate does not contain every element assigned to this pallet.");
        }

        if (columnCandidate.Columns.Any(column => column.Elements.Count == 0))
        {
            return PalletLayoutCandidateBuildResult.Failure("A column cannot be empty.");
        }

        var plannedElementIds = columnCandidate.Columns
            .SelectMany(column => column.Elements)
            .Select(element => element.Element.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        var assignedElementIds = load.Elements
            .Select(element => element.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        if (!plannedElementIds.SequenceEqual(assignedElementIds, StringComparer.Ordinal))
        {
            return PalletLayoutCandidateBuildResult.Failure(
                "The column candidate must contain each assigned element exactly once.");
        }

        var pallet = load.PalletDefinition;
        if (pallet.LengthMm <= 0 || pallet.WidthMm <= 0 || pallet.HeightMm < 0 ||
            pallet.MaxHeightMm <= 0 || pallet.MaxWeightKg <= 0 || pallet.OwnWeightKg < 0 ||
            pallet.AllowedOverhangMm < 0)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                "The selected pallet definition has invalid dimensions or weight limits.");
        }

        var spreadAxisMm = direction == PalletPlacementDirection.AlongLength
            ? pallet.WidthMm
            : pallet.LengthMm;
        var longitudinalAxisMm = direction == PalletPlacementDirection.AlongLength
            ? pallet.LengthMm
            : pallet.WidthMm;
        var configuredPalletLengthMm = direction == PalletPlacementDirection.AlongLength
            ? pallet.LengthMm
            : pallet.WidthMm;

        if (settings.MaxPackedPalletLengthMm is int maxLength && configuredPalletLengthMm > maxLength)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                "The pallet exceeds the configured maximum packed-pallet length.",
                PackingFailureKind.PalletLength);
        }

        var overhangMm = pallet.AllowedOverhangMm;
        var availableSpreadMm = spreadAxisMm + 2 * overhangMm;
        var orderedColumns = OrderColumnsTallestAtTheSides(columnCandidate.Columns);
        var spreadSizes = new List<int>(orderedColumns.Count);
        var longitudinalSizes = new List<int>(orderedColumns.Count);

        foreach (var column in orderedColumns)
        {
            var dimensions = column.Elements.Select(element => element.GetPalletAxisDimensions(direction)).ToArray();
            var columnLengthMm = dimensions.Max(value => value.LengthMm);
            var columnWidthMm = dimensions.Max(value => value.WidthMm);

            var sizeOnSpreadAxis = direction == PalletPlacementDirection.AlongLength
                ? columnWidthMm
                : columnLengthMm;
            var sizeOnLongitudinalAxis = direction == PalletPlacementDirection.AlongLength
                ? columnLengthMm
                : columnWidthMm;

            if (sizeOnLongitudinalAxis > longitudinalAxisMm + 2 * overhangMm)
            {
                return PalletLayoutCandidateBuildResult.Failure(
                    "A column exceeds the pallet dimension along the selected placement direction.",
                    PackingFailureKind.ColumnLength);
            }

            if (sizeOnSpreadAxis > availableSpreadMm)
            {
                return PalletLayoutCandidateBuildResult.Failure(
                    "A column is wider than the space available across the pallet.",
                    PackingFailureKind.ColumnWidth);
            }

            spreadSizes.Add(sizeOnSpreadAxis);
            longitudinalSizes.Add(sizeOnLongitudinalAxis);
        }

        if (spreadSizes.Sum(size => (long)size) > availableSpreadMm)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                "The columns do not fit next to each other even without spacing.",
                PackingFailureKind.ColumnRowWidth);
        }

        var minimumSpacingMm = settings.MinElementSpacingMm ?? 0;
        if (minimumSpacingMm < 0)
        {
            return PalletLayoutCandidateBuildResult.Failure("Minimum element spacing cannot be negative.");
        }

        if (!CenteredColumnLayoutPlanner.TryPlan(
                spreadSizes,
                availableSpreadMm,
                minimumSpacingMm,
                out var spreadOffsets))
        {
            return PalletLayoutCandidateBuildResult.Failure(
                "The columns do not fit on the pallet with the configured minimum spacing.",
                PackingFailureKind.ColumnSpacing);
        }

        var tallestColumnMm = columnCandidate.MaximumColumnHeightMm;
        var totalHeightMm = pallet.HeightMm + tallestColumnMm;
        var allowedTotalHeightMm = settings.MaxPackedPalletHeightMm ?? pallet.MaxHeightMm;
        if (totalHeightMm > allowedTotalHeightMm || tallestColumnMm > pallet.MaxHeightMm)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                "The packed pallet exceeds the pallet definition or configured height limit.",
                PackingFailureKind.PalletHeight);
        }

        if (settings.MaxStackingHeightMm is int maxStackingHeight && tallestColumnMm > maxStackingHeight)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                "A column exceeds the configured maximum height above the pallet.",
                PackingFailureKind.Stacking);
        }

        var totalWeightKg = pallet.OwnWeightKg + columnCandidate.TotalWeightKg;
        var allowedWeightKg = settings.MaxPackedPalletWeightKg is decimal configuredMaxWeight
            ? Math.Min(configuredMaxWeight, pallet.MaxWeightKg)
            : pallet.MaxWeightKg;
        if (totalWeightKg > allowedWeightKg)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                "The packed pallet exceeds the pallet definition or configured weight limit.",
                PackingFailureKind.PalletWeight);
        }

        if (settings.MaxHeightWidthFactor is decimal maxHeightWidthFactor)
        {
            if (maxHeightWidthFactor <= 0)
            {
                return PalletLayoutCandidateBuildResult.Failure(
                    "The maximum height-to-width factor must be greater than zero.");
            }

            if (totalHeightMm > pallet.WidthMm * maxHeightWidthFactor)
            {
                return PalletLayoutCandidateBuildResult.Failure(
                    "The packed pallet exceeds the configured maximum height-to-width factor.",
                    PackingFailureKind.HeightWidthRatio);
            }
        }

        var placements = new PalletColumnPlacement[orderedColumns.Count];
        for (var index = 0; index < orderedColumns.Count; index++)
        {
            var spreadOffset = spreadOffsets[index] - overhangMm;
            var longitudinalOffset = (longitudinalAxisMm - longitudinalSizes[index]) / 2;

            placements[index] = direction == PalletPlacementDirection.AlongLength
                ? new PalletColumnPlacement(
                    index,
                    longitudinalOffset,
                    spreadOffset,
                    longitudinalSizes[index],
                    spreadSizes[index],
                    orderedColumns[index])
                : new PalletColumnPlacement(
                    index,
                    spreadOffset,
                    longitudinalOffset,
                    spreadSizes[index],
                    longitudinalSizes[index],
                    orderedColumns[index]);
        }

        var candidate = new PalletLayoutCandidate(
            load,
            direction,
            columnCandidate,
            placements,
            totalHeightMm,
            totalWeightKg);

        return PalletLayoutCandidateBuildResult.Success(candidate);
    }

    private static IReadOnlyList<PalletColumn> OrderColumnsTallestAtTheSides(
        IReadOnlyList<PalletColumn> columns)
    {
        var tallestFirst = columns
            .OrderByDescending(column => column.HeightMm)
            .ThenByDescending(column => column.WeightKg)
            .ThenBy(column => column.Elements
                .Select(element => element.Element.Id)
                .OrderBy(id => id, StringComparer.Ordinal)
                .First(), StringComparer.Ordinal)
            .ToArray();

        var ordered = new PalletColumn[tallestFirst.Length];
        var left = 0;
        var right = ordered.Length - 1;

        for (var index = 0; index < tallestFirst.Length; index++)
        {
            if (index % 2 == 0)
            {
                ordered[left++] = tallestFirst[index];
            }
            else
            {
                ordered[right--] = tallestFirst[index];
            }
        }

        return ordered;
    }
}

using System.Globalization;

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
        var placementAxisName = direction == PalletPlacementDirection.AlongLength
            ? "pallens længde"
            : "pallens bredde";
        var crossAxisName = direction == PalletPlacementDirection.AlongLength
            ? "pallens bredde"
            : "pallens længde";

        if (settings.MaxPackedPalletLengthMm is int maxLength && configuredPalletLengthMm > maxLength)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                $"{char.ToUpperInvariant(placementAxisName[0]) + placementAxisName[1..]} er {configuredPalletLengthMm} mm, men indstillingen Maks. længde er {maxLength} mm.",
                PackingFailureKind.PalletLength);
        }

        var overhangMm = pallet.AllowedOverhangMm;
        var availableSpreadMm = spreadAxisMm + 2 * overhangMm;
        var orderedColumns = OrderColumnsByCombinedProfile(columnCandidate.Columns, direction);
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
                    $"Søjlens mål kræver {sizeOnLongitudinalAxis} mm langs {placementAxisName}; {placementAxisName} med tilladt overhæng er {longitudinalAxisMm + 2 * overhangMm} mm.",
                    PackingFailureKind.ColumnLength);
            }

            if (sizeOnSpreadAxis > availableSpreadMm)
            {
                return PalletLayoutCandidateBuildResult.Failure(
                    $"Søjlens mål kræver {sizeOnSpreadAxis} mm i {crossAxisName}; {crossAxisName} med tilladt overhæng er {availableSpreadMm} mm.",
                    PackingFailureKind.ColumnWidth);
            }

            spreadSizes.Add(sizeOnSpreadAxis);
            longitudinalSizes.Add(sizeOnLongitudinalAxis);
        }

        if (spreadSizes.Sum(size => (long)size) > availableSpreadMm)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                $"Søjlerne kræver tilsammen {spreadSizes.Sum(size => (long)size)} mm på tværs; der er kun {availableSpreadMm} mm til rådighed, selv uden afstand mellem søjlerne.",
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
                $"Søjlerne kan være på pallen uden afstand, men ikke med den krævede minimumsafstand på {minimumSpacingMm} mm. Til rådighed: {availableSpreadMm} mm.",
                PackingFailureKind.ColumnSpacing);
        }

        var tallestColumnMm = columnCandidate.MaximumColumnHeightMm;
        var totalHeightMm = pallet.HeightMm + tallestColumnMm;
        var allowedTotalHeightMm = settings.MaxPackedPalletHeightMm ?? pallet.MaxHeightMm;
        if (totalHeightMm > allowedTotalHeightMm || tallestColumnMm > pallet.MaxHeightMm)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                $"Den samlede højde bliver {totalHeightMm} mm inkl. palle. Grænsen er {allowedTotalHeightMm} mm inkl. palle{(tallestColumnMm > pallet.MaxHeightMm ? $"; palledefinitionens grænse for elementer oven på pallen er {pallet.MaxHeightMm} mm" : string.Empty)}.",
                PackingFailureKind.PalletHeight);
        }

        var totalWeightKg = pallet.OwnWeightKg + columnCandidate.TotalWeightKg;
        var allowedWeightKg = settings.MaxPackedPalletWeightKg is decimal configuredMaxWeight
            ? Math.Min(configuredMaxWeight, pallet.MaxWeightKg)
            : pallet.MaxWeightKg;
        if (totalWeightKg > allowedWeightKg)
        {
            return PalletLayoutCandidateBuildResult.Failure(
                $"Pallens samlede vægt bliver {FormatWeight(totalWeightKg)} kg inkl. palle; den laveste gældende grænse er {FormatWeight(allowedWeightKg)} kg.",
                PackingFailureKind.PalletWeight);
        }

        if (settings.MaxHeightWidthFactor is decimal maxHeightWidthFactor)
        {
            if (maxHeightWidthFactor <= 0)
            {
                return PalletLayoutCandidateBuildResult.Failure(
                    "Maksimal højde/bredde faktor skal være større end 0.");
            }

            if (totalHeightMm > pallet.WidthMm * maxHeightWidthFactor)
            {
                return PalletLayoutCandidateBuildResult.Failure(
                    $"Den samlede højde bliver {totalHeightMm} mm, men højde/bredde-faktoren tillader højst {Math.Floor(pallet.WidthMm * maxHeightWidthFactor)} mm for denne pallebredde ({pallet.WidthMm} mm × {maxHeightWidthFactor.ToString("0.##", CultureInfo.GetCultureInfo("da-DK"))}).",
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

    private static string FormatWeight(decimal weightKg) =>
        weightKg.ToString("0.##", CultureInfo.GetCultureInfo("da-DK"));

    private static IReadOnlyList<PalletColumn> OrderColumnsByCombinedProfile(
        IReadOnlyList<PalletColumn> columns,
        PalletPlacementDirection direction)
    {
        var profiles = columns
            .Select(column => new
            {
                Column = column,
                HeightMm = column.HeightMm,
                LongitudinalLengthMm = column.Elements
                    .Select(element => element.GetPalletAxisDimensions(direction))
                    .Max(dimensions => direction == PalletPlacementDirection.AlongLength
                        ? dimensions.LengthMm
                        : dimensions.WidthMm)
            })
            .ToArray();

        var tallestMm = profiles.Max(profile => profile.HeightMm);
        var longestMm = profiles.Max(profile => profile.LongitudinalLengthMm);
        var largestProfilesFirst = profiles
            .OrderByDescending(profile =>
                (double)profile.HeightMm / tallestMm +
                (double)profile.LongitudinalLengthMm / longestMm)
            .ThenByDescending(profile => profile.HeightMm)
            .ThenByDescending(profile => profile.LongitudinalLengthMm)
            .ThenByDescending(profile => profile.Column.WeightKg)
            .ThenBy(profile => profile.Column.Elements
                .Select(element => element.Element.Id)
                .OrderBy(id => id, StringComparer.Ordinal)
                .First(), StringComparer.Ordinal)
            .Select(profile => profile.Column)
            .ToArray();

        var ordered = new PalletColumn[largestProfilesFirst.Length];
        var left = 0;
        var right = ordered.Length - 1;

        for (var index = 0; index < largestProfilesFirst.Length; index++)
        {
            if (index % 2 == 0)
            {
                ordered[left++] = largestProfilesFirst[index];
            }
            else
            {
                ordered[right--] = largestProfilesFirst[index];
            }
        }

        return ordered;
    }
}

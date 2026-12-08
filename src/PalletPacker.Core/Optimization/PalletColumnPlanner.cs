using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// Builds legal, approximately height-balanced columns for one pallet direction.
/// This first draft plans stacks only; fitting the columns onto a specific pallet and
/// selecting among complete packing plans are separate steps.
/// </summary>
public sealed class PalletColumnPlanner
{
    public bool TryPlan(
        IReadOnlyList<Element> elements,
        int targetColumnCount,
        PalletPlacementDirection direction,
        PalletOptimizationSettings settings,
        out IReadOnlyList<PalletColumn> columns,
        int? palletMaxHeightMm = null)
    {
        var plan = CreatePlans(elements, targetColumnCount, direction, settings, palletMaxHeightMm)
            .FirstOrDefault();
        columns = plan ?? Array.Empty<PalletColumn>();
        return plan is not null;
    }

    internal IEnumerable<IReadOnlyList<PalletColumn>> CreatePlans(
        IReadOnlyList<Element> elements,
        int targetColumnCount,
        PalletPlacementDirection direction,
        PalletOptimizationSettings settings,
        int? palletMaxHeightMm,
        PalletDefinition? pallet = null)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(settings);

        if (elements.Any(element => element is null))
        {
            throw new ArgumentException("Element lists cannot contain null entries.", nameof(elements));
        }

        if (elements.Count == 0)
        {
            yield return Array.Empty<PalletColumn>();
            yield break;
        }

        if (targetColumnCount < 1 || targetColumnCount > elements.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(targetColumnCount));
        }

        if (elements.Any(element =>
                element.WeightKg <= 0 ||
                element.HeightMm <= 0 ||
                element.LengthMm <= 0 ||
                element.WidthMm <= 0))
        {
            throw new ArgumentException("Elements must have positive weights and dimensions.", nameof(elements));
        }

        var orderedElements = elements
            .OrderBy(element => element.MaxOtherElementsOnPallet)
            .ThenByDescending(element => element.WeightKg)
            .ThenByDescending(element => element.HeightMm)
            .ThenBy(element => element.Id, StringComparer.Ordinal)
            .ToArray();

        if (orderedElements.Length == 1)
        {
            var orientations = GetAllowedOrientations(orderedElements[0], true, settings, palletMaxHeightMm)
                .OrderBy(oriented => oriented.IsLaidDown)
                .ThenBy(oriented => oriented.HeightMm)
                .ThenBy(oriented => oriented.IsTurned);

            foreach (var orientation in orientations)
            {
                // With a pallet, the layout check can report why each orientation failed.
                if (pallet is not null || settings.MaxStackingHeightMm is not int height || orientation.HeightMm <= height)
                {
                    yield return [new PalletColumn([orientation])];
                }
            }

            yield break;
        }

        var choices = orderedElements
            .Select(element => GetAllowedOrientations(element, false, settings, palletMaxHeightMm))
            .ToArray();
        var lowerFirst = BuildColumns(choices, targetColumnCount, direction, settings, pallet, preferUnturned: false);
        if (lowerFirst is not null)
        {
            yield return lowerFirst;
        }

        if (choices.Any(orientations => orientations.Count > 1))
        {
            // Trying unturned bases can change which elements can share a stack.
            var unturnedFirst = BuildColumns(choices, targetColumnCount, direction, settings, pallet, preferUnturned: true);
            if (unturnedFirst is not null && (lowerFirst is null ||
                !lowerFirst.Zip(unturnedFirst).All(pair => pair.First.Elements.SequenceEqual(pair.Second.Elements))))
            {
                yield return unturnedFirst;
            }
        }
    }

    private static IReadOnlyList<PalletColumn>? BuildColumns(
        IReadOnlyList<OrientedElement>[] choices,
        int targetColumnCount,
        PalletPlacementDirection direction,
        PalletOptimizationSettings settings,
        PalletDefinition? pallet,
        bool preferUnturned)
    {
        var plannedColumns = new List<List<OrientedElement>>(targetColumnCount);

        for (var index = 0; index < targetColumnCount; index++)
        {
            var orientation = choices[index]
                .Where(oriented => settings.MaxStackingHeightMm is not int height || oriented.HeightMm <= height)
                .OrderByDescending(oriented => FitsFootprint(oriented, direction, pallet))
                .ThenBy(oriented => preferUnturned && oriented.IsTurned)
                .ThenBy(oriented => oriented.HeightMm)
                .ThenBy(oriented => oriented.IsTurned)
                .FirstOrDefault();

            if (orientation is null)
            {
                return null;
            }

            plannedColumns.Add([orientation]);
        }

        foreach (var orientations in choices.Skip(targetColumnCount))
        {
            var placement = plannedColumns
                .SelectMany((column, columnIndex) => orientations
                    .Where(oriented => CanStack(column, oriented, direction, settings))
                    .Select(oriented => new
                    {
                        ColumnIndex = columnIndex,
                        Oriented = oriented,
                        HeightAfterPlacement = column.Sum(item => item.HeightMm) + oriented.HeightMm
                    }))
                .OrderByDescending(candidate => FitsFootprint(candidate.Oriented, direction, pallet))
                .ThenBy(candidate => preferUnturned && candidate.Oriented.IsTurned)
                .ThenBy(candidate => candidate.HeightAfterPlacement)
                .ThenBy(candidate => candidate.Oriented.IsTurned)
                .ThenBy(candidate => candidate.ColumnIndex)
                .FirstOrDefault();

            if (placement is null)
            {
                return null;
            }

            plannedColumns[placement.ColumnIndex].Add(placement.Oriented);
        }

        return plannedColumns
            .Select(column => new PalletColumn(column.ToArray()))
            .ToArray();
    }

    private static bool FitsFootprint(OrientedElement element, PalletPlacementDirection direction, PalletDefinition? pallet)
    {
        if (pallet is null)
        {
            return true;
        }

        var (length, width) = element.GetPalletAxisDimensions(direction);
        var overhang = 2L * pallet.AllowedOverhangMm;
        return length <= pallet.LengthMm + overhang && width <= pallet.WidthMm + overhang;
    }

    private static bool CanStack(
        IReadOnlyList<OrientedElement> column,
        OrientedElement upper,
        PalletPlacementDirection direction,
        PalletOptimizationSettings settings)
    {
        if (column.Count == 0 || upper.IsLaidDown)
        {
            return false;
        }

        if (settings.MaxLayers is int maxLayers && column.Count + 1 > maxLayers)
        {
            return false;
        }

        if (settings.MaxStackedElementWeightKg is decimal maxStackedWeight &&
            upper.Element.WeightKg > maxStackedWeight)
        {
            return false;
        }

        var newHeight = column.Sum(item => item.HeightMm) + upper.HeightMm;
        if (settings.MaxStackingHeightMm is int maxStackingHeight && newHeight > maxStackingHeight)
        {
            return false;
        }

        var support = column[^1];
        var (upperLength, upperWidth) = upper.GetPalletAxisDimensions(direction);
        var (supportLength, supportWidth) = support.GetPalletAxisDimensions(direction);

        if (!StackedElementFootprintRule.IsAllowed(
                upperLength,
                upperWidth,
                supportLength,
                supportWidth,
                settings.MaxTotalStackedElementOverhangPercent))
        {
            return false;
        }

        if (settings.MaxStackWeightPercentOfElementOwnWeight is decimal maxStackWeightPercent)
        {
            for (var supportIndex = 0; supportIndex < column.Count; supportIndex++)
            {
                var weightAbove = upper.Element.WeightKg + column
                    .Skip(supportIndex + 1)
                    .Sum(item => item.Element.WeightKg);
                var supportedWeightLimit = column[supportIndex].Element.WeightKg *
                                           maxStackWeightPercent / 100m;

                if (weightAbove > supportedWeightLimit)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static IReadOnlyList<OrientedElement> GetAllowedOrientations(
        Element element,
        bool allowLayingDown,
        PalletOptimizationSettings settings,
        int? palletMaxHeightMm)
    {
        var orientations = new List<OrientedElement>
        {
            // The large face is LengthMm × HeightMm. WidthMm is the thickness.
            new(element, element.HeightMm, element.LengthMm, element.WidthMm, false, false)
        };

        var exceedsPalletMaxHeight = palletMaxHeightMm is int maxHeight && element.HeightMm > maxHeight;
        var isUnderRotationWeightLimit = settings.MaxRotationWeightKg is not decimal maxRotationWeight ||
                                        element.WeightKg <= maxRotationWeight;
        if (element.CanRotate && isUnderRotationWeightLimit &&
            (!exceedsPalletMaxHeight || settings.AllowRotationAboveMaxHeight))
        {
            orientations.Add(
                new OrientedElement(element, element.LengthMm, element.HeightMm, element.WidthMm, true, false));
        }

        if (allowLayingDown)
        {
            orientations.Add(
                new OrientedElement(element, element.WidthMm, element.LengthMm, element.HeightMm, false, true));
        }

        return orientations;
    }
}

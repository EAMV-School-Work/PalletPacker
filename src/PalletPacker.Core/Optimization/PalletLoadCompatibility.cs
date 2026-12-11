using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

public sealed record PalletLoadCompatibilityResult(bool IsCompatible, string? Reason = null);

public static class PalletLoadCompatibility
{
    /// <summary>
    /// Checks hard pallet-level rules before the combined elements are passed to column planning.
    /// Marks do not make a load indivisible; matching marks are handled as a placement preference.
    /// </summary>
    public static PalletLoadCompatibilityResult Check(
        IReadOnlyList<PalletPackingUnit> unitsAlreadyAssigned,
        PalletPackingUnit candidate,
        PalletDefinition palletDefinition)
    {
        ArgumentNullException.ThrowIfNull(unitsAlreadyAssigned);
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(palletDefinition);

        if (!palletDefinition.IsActive || palletDefinition.IsArchived)
        {
            return Incompatible("The pallet definition is inactive or archived.");
        }

        var allUnits = unitsAlreadyAssigned.Append(candidate).ToArray();
        var invalidUnit = allUnits.FirstOrDefault(unit => !unit.IsPlaceable);
        if (invalidUnit is not null)
        {
            return Incompatible(invalidUnit.Issues.FirstOrDefault() ??
                "A packing unit has no compatible pallet definition.");
        }

        if (allUnits.Any(unit => unit.EligiblePalletDefinitions.All(
                definition => definition.Id != palletDefinition.Id)))
        {
            return Incompatible(
                "The pallet definition is not allowed for every element in the combined load.");
        }

        var elements = allUnits.SelectMany(unit => unit.Elements).ToArray();
        var otherElementCount = elements.Length - 1;

        foreach (var element in elements)
        {
            if (otherElementCount > element.MaxOtherElementsOnPallet)
            {
                return Incompatible(
                    $"Element {element.Id} allows at most {element.MaxOtherElementsOnPallet} other element(s) on the pallet.");
            }
        }

        return new PalletLoadCompatibilityResult(true);
    }

    private static PalletLoadCompatibilityResult Incompatible(string reason)
    {
        return new PalletLoadCompatibilityResult(false, reason);
    }
}

using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// An element prepared before column planning, with its own eligible pallet definitions.
/// The mark is carried as affinity metadata and does not make other matching elements part
/// of this unit.
/// </summary>
public sealed record PalletPackingUnit(
    ElementPackingGroup Group,
    IReadOnlyList<PalletDefinition> EligiblePalletDefinitions,
    IReadOnlyList<string> Issues)
{
    public IReadOnlyList<Element> Elements => Group.Elements;
    public bool IsPlaceable => Issues.Count == 0 && EligiblePalletDefinitions.Count > 0;
    public bool MustBeAlone => Elements.Any(element => element.MaxOtherElementsOnPallet == 0);
}

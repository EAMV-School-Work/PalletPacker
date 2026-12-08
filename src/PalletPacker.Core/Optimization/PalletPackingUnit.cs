using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// An indivisible set of elements prepared before column planning. Elements in a marked
/// unit must stay together; eligible pallet definitions are common to every member.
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

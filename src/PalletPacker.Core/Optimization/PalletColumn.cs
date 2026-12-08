namespace PalletPacker.Core.Optimization;

/// <summary>
/// A provisional vertical stack, stored from the pallet upward.
/// </summary>
public sealed record PalletColumn(IReadOnlyList<OrientedElement> Elements)
{
    public int HeightMm => Elements.Sum(element => element.HeightMm);
    public decimal WeightKg => Elements.Sum(element => element.Element.WeightKg);
}

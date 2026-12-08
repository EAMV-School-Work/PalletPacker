using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// Elements in one group must be assigned to the same pallet. Unmarked elements form
/// individual groups so they remain independently placeable.
/// </summary>
public sealed record ElementPackingGroup(
    string? Mark,
    IReadOnlyList<Element> Elements)
{
    public decimal TotalWeightKg => Elements.Sum(element => element.WeightKg);
}

using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// A pre-processing unit containing one element. Mark is affinity metadata used when
/// selecting among compatible pallet loads; it does not bind matching elements together.
/// </summary>
public sealed record ElementPackingGroup(
    string? Mark,
    IReadOnlyList<Element> Elements)
{
    public decimal TotalWeightKg => Elements.Sum(element => element.WeightKg);
}

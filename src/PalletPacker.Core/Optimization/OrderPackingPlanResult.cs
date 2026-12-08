namespace PalletPacker.Core.Optimization;

/// <summary>A complete or partial draft packing plan for exactly one order.</summary>
public sealed record OrderPackingPlanResult(
    string OrderId,
    IReadOnlyList<PackedPalletPlan> Pallets,
    IReadOnlyList<UnpackedElementFailure> UnpackedElements)
{
    public bool IsComplete => UnpackedElements.Count == 0;
}

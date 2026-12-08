namespace PalletPacker.Core.Optimization;

/// <summary>
/// A first hard-rule partition of an order into candidate pallet loads.
/// Geometry has not yet been checked, so a later layout step may need to split a load.
/// </summary>
public sealed record OrderPalletPartition(
    IReadOnlyList<PalletLoadCandidate> Loads,
    IReadOnlyList<PackingUnitFailure> UnplaceableUnits);

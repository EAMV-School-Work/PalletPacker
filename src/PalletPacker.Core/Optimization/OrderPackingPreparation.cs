namespace PalletPacker.Core.Optimization;

/// <summary>
/// Hard-rule preprocessing for an order, performed before any columns are generated.
/// </summary>
public sealed record OrderPackingPreparation(IReadOnlyList<PalletPackingUnit> Units)
{
    public IReadOnlyList<PalletPackingUnit> UnplaceableUnits =>
        Units.Where(unit => !unit.IsPlaceable).ToArray();
}

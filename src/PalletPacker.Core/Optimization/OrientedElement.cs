using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// One element with the dimensions it uses in a draft column. Footprint dimensions are
/// mapped to the pallet axes by the selected pallet placement direction.
/// </summary>
public sealed record OrientedElement(
    Element Element,
    int HeightMm,
    int FootprintLengthMm,
    int FootprintWidthMm,
    bool IsTurned,
    bool IsLaidDown)
{
    public (int LengthMm, int WidthMm) GetPalletAxisDimensions(PalletPlacementDirection direction) =>
        direction switch
        {
            PalletPlacementDirection.AlongLength => (FootprintLengthMm, FootprintWidthMm),
            PalletPlacementDirection.AlongWidth => (FootprintWidthMm, FootprintLengthMm),
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };
}

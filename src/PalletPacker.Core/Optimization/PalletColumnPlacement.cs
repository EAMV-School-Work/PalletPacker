namespace PalletPacker.Core.Optimization;

/// <summary>
/// Coordinates for one column on the pallet's top surface. X is pallet length and Z is
/// pallet width; the coordinate is the lower-left corner of the column footprint.
/// </summary>
public sealed record PalletColumnPlacement(
    int ColumnIndex,
    int Xmm,
    int Zmm,
    int FootprintLengthMm,
    int FootprintWidthMm,
    PalletColumn Column);

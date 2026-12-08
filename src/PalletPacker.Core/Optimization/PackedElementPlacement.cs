namespace PalletPacker.Core.Optimization;

/// <summary>One element's resulting orientation and origin on a packed pallet.</summary>
public sealed record PackedElementPlacement(
    string ElementId,
    int Xmm,
    int Ymm,
    int Zmm,
    string PlacementDirectionCode,
    bool IsTurned,
    bool IsLaidDown)
{
    public int ColumnIndex { get; init; }
    public int LengthMm { get; init; }
    public int HeightMm { get; init; }
    public int WidthMm { get; init; }
}

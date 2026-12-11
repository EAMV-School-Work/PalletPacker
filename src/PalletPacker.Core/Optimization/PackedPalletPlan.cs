namespace PalletPacker.Core.Optimization;

public sealed record PackedPalletPlan(
    int SequenceNumber,
    int PalletDefinitionId,
    string PalletDefinitionName,
    string PalletTypeCode,
    PalletPlacementDirection Direction,
    int TotalHeightMm,
    decimal TotalWeightKg,
    IReadOnlyList<PackedElementPlacement> Elements)
{
    public int PalletLengthMm { get; init; }
    public int PalletWidthMm { get; init; }
    public int PalletDeckHeightMm { get; init; }
    public bool RequiresManualPlacement { get; init; }
    public IReadOnlyList<string> ManualElementIds { get; init; } = Array.Empty<string>();
}

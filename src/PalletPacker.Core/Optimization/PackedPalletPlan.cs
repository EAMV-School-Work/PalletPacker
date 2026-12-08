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
    public bool RequiresManualPlacement { get; init; }
    public IReadOnlyList<string> ManualElementIds { get; init; } = Array.Empty<string>();
}

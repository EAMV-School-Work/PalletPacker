namespace PalletPacker.Core.Optimization;

/// <summary>
/// A geometrically feasible arrangement of columns on a specific pallet definition.
/// Element-level coordinates can be derived by walking each column from the pallet upward.
/// </summary>
public sealed record PalletLayoutCandidate(
    PalletLoadCandidate Load,
    PalletPlacementDirection Direction,
    PalletColumnCandidate ColumnCandidate,
    IReadOnlyList<PalletColumnPlacement> Placements,
    int TotalHeightMm,
    decimal TotalWeightKg);

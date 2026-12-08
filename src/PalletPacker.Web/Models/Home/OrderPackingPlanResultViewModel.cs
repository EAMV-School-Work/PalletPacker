namespace PalletPacker.Web.Models.Home;

public sealed record OrderPackingPlanResultViewModel(
    string OrderId,
    IReadOnlyList<PackedPalletResultViewModel> Pallets,
    IReadOnlyList<UnpackedGroupResultViewModel> UnpackedGroups)
{
    public int PlacedElementCount => Pallets.Where(pallet => !pallet.RequiresManualPlacement).Sum(pallet => pallet.ElementCount);
    public int ManualPlacementElementCount => Pallets.Where(pallet => pallet.RequiresManualPlacement).Sum(pallet => pallet.ElementCount);
    public int UnpackedElementCount => UnpackedGroups.Sum(group => group.ElementIds.Count);
    public int TotalElementCount => PlacedElementCount + ManualPlacementElementCount + UnpackedElementCount;
    public bool IsComplete => UnpackedElementCount == 0;
    public bool RequiresManualPlacement => ManualPlacementElementCount > 0;
}

public sealed record PackedPalletResultViewModel(
    int SequenceNumber,
    string PalletDefinitionName,
    string Direction,
    string ViewingInstruction,
    int TotalHeightMm,
    decimal TotalWeightKg,
    IReadOnlyList<PackedColumnResultViewModel> Columns,
    bool RequiresManualPlacement,
    IReadOnlyList<string> ManualElementIds)
{
    public int ElementCount => RequiresManualPlacement
        ? ManualElementIds.Count
        : Columns.Sum(column => column.Elements.Count);
}

public sealed record PackedColumnResultViewModel(
    int Number,
    int? GapFromPreviousMm,
    IReadOnlyList<PackedElementResultViewModel> Elements);

public sealed record PackedElementResultViewModel(
    string ElementId,
    string Orientation,
    string Instruction,
    int Xmm,
    int Ymm,
    int Zmm,
    int LengthMm,
    int HeightMm,
    int WidthMm);

public sealed record UnpackedGroupResultViewModel(
    string? Mark,
    IReadOnlyList<string> ElementIds,
    string Reason);

using PalletPacker.Core.Optimization;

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
    public IReadOnlyList<string> ManualRecommendationTypeNames => Pallets
        .Where(pallet => pallet.RequiresManualPlacement)
        .Select(pallet => pallet.PalletDefinitionName)
        .Distinct(StringComparer.Ordinal)
        .ToArray();
    public bool IsComplete => UnpackedElementCount == 0;
    public bool RequiresManualPlacement => ManualPlacementElementCount > 0;
}

public sealed record PackedPalletResultViewModel(
    int SequenceNumber,
    string PalletDefinitionName,
    int PalletLengthMm,
    int PalletWidthMm,
    int PalletDeckHeightMm,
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
    PackingFailureKind Kind,
    string Title,
    string Reason,
    IReadOnlyList<UnpackedElementResultViewModel> Elements)
{
    public IReadOnlyList<string> ElementIds => Elements.Select(element => element.ElementId).ToArray();
    public string? Mark => Elements.Select(element => element.Mark).Distinct(StringComparer.Ordinal).Count() == 1
        ? Elements[0].Mark
        : null;
}

public sealed record UnpackedElementResultViewModel(
    string ElementId,
    string? Mark);

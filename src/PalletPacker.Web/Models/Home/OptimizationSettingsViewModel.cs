namespace PalletPacker.Web.Models.Home;

public sealed class OptimizationSettingsViewModel
{
    public int? MaxPackedPalletHeightMm { get; init; }
    public int? MaxPackedPalletLengthMm { get; init; }
    public decimal? MaxPackedPalletWeightKg { get; init; }
    public int? MinElementSpacingMm { get; init; }
    public int? MaxLayers { get; init; }
    public int? MaxStackingHeightMm { get; init; }
    public decimal? MaxStackedElementWeightKg { get; init; }
    public decimal? MaxTotalStackedElementOverhangPercent { get; init; }
    public decimal? MaxStackWeightPercentOfElementOwnWeight { get; init; }
    public decimal? MaxHeightWidthFactor { get; init; }
    public decimal? MaxRotationWeightKg { get; init; }
    public bool AllowRotationAboveMaxHeight { get; init; }
}

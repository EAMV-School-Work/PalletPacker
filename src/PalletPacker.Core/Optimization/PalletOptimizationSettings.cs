namespace PalletPacker.Core.Optimization;

/// <summary>
/// Default values shown by the optimization form and applied when a field is left empty.
/// Optional product-specific limits remain disabled when their setting is null.
/// </summary>
public static class PalletOptimizationDefaults
{
    public const int MaxPackedPalletHeightMm = 1400;
    public const int MaxPackedPalletLengthMm = 2400;
    public const decimal MaxPackedPalletWeightKg = 800m;
    public const int MinElementSpacingMm = 0;
    public const int MaxLayers = 6;
    public const int MaxStackingHeightMm = 1250;
    public const decimal MaxStackWeightPercentOfElementOwnWeight = 125m;
    public const decimal MaxTotalStackedElementOverhangPercent = 5m;
    public const decimal MaxHeightWidthFactor = 1.5m;
    public const bool AllowRotationAboveMaxHeight = false;
    public const string NoLimitPlaceholder = "Ingen grænse";
}

/// <summary>
/// Constraints and preferences used while generating a packing plan for one order.
/// Null optional limits are treated as unrestricted.
/// </summary>
public sealed record PalletOptimizationSettings
{
    public int? MaxPackedPalletHeightMm { get; init; } = PalletOptimizationDefaults.MaxPackedPalletHeightMm;
    public int? MaxPackedPalletLengthMm { get; init; } = PalletOptimizationDefaults.MaxPackedPalletLengthMm;
    public decimal? MaxPackedPalletWeightKg { get; init; } = PalletOptimizationDefaults.MaxPackedPalletWeightKg;
    public int? MinElementSpacingMm { get; init; } = PalletOptimizationDefaults.MinElementSpacingMm;
    public decimal? MaxHeightWidthFactor { get; init; } = PalletOptimizationDefaults.MaxHeightWidthFactor;
    public decimal MaxTotalStackedElementOverhangPercent { get; init; } = PalletOptimizationDefaults.MaxTotalStackedElementOverhangPercent;
    public decimal? MaxStackedElementWeightKg { get; init; }
    public decimal? MaxRotationWeightKg { get; init; }
    public bool AllowRotationAboveMaxHeight { get; init; } = PalletOptimizationDefaults.AllowRotationAboveMaxHeight;
    public decimal? MaxStackWeightPercentOfElementOwnWeight { get; init; } =
        PalletOptimizationDefaults.MaxStackWeightPercentOfElementOwnWeight;
    public int? MaxLayers { get; init; } = PalletOptimizationDefaults.MaxLayers;
    public int? MaxStackingHeightMm { get; init; } = PalletOptimizationDefaults.MaxStackingHeightMm;
}

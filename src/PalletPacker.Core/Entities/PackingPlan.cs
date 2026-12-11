namespace PalletPacker.Core.Entities;

public class PackingPlan
{
    public int PackingPlanId { get; set; }
    public string OrderId { get; set; } = "";
    public Order Order { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public bool IsComplete { get; set; }

    public int? MaxPackedPalletHeightMm { get; set; }
    public int? MaxPackedPalletLengthMm { get; set; }
    public decimal? MaxPackedPalletWeightKg { get; set; }
    public int? MinElementSpacingMm { get; set; }
    public int? MaxLayers { get; set; }
    public int? MaxStackingHeightMm { get; set; }
    public decimal? MaxStackedElementWeightKg { get; set; }
    public decimal MaxTotalStackedElementOverhangPercent { get; set; }
    public decimal? MaxStackWeightPercentOfElementOwnWeight { get; set; }
    public decimal? MaxHeightWidthFactor { get; set; }
    public decimal? MaxRotationWeightKg { get; set; }
    public bool AllowRotationAboveMaxHeight { get; set; }

    public ICollection<PackedPallet> Pallets { get; set; } = new List<PackedPallet>();
    public ICollection<UnpackedPlanElement> UnpackedElements { get; set; } = new List<UnpackedPlanElement>();
}

namespace PalletPacker.Core.Entities;

public class PackedPallet
{
    public int PackedPalletId { get; set; }
    public int PackingPlanId { get; set; }
    public PackingPlan PackingPlan { get; set; } = null!;
    public int PalletDefinitionId { get; set; }
    public PalletDefinition PalletDefinition { get; set; } = null!;

    public int SequenceNumber { get; set; }
    public string PalletDefinitionName { get; set; } = "";
    public string PalletTypeCode { get; set; } = "";
    public string PalletTypeDisplayName { get; set; } = "";
    public int PalletLengthMm { get; set; }
    public int PalletWidthMm { get; set; }
    public int PalletHeightMm { get; set; }
    public decimal PalletOwnWeightKg { get; set; }
    public string PlacementDirectionCode { get; set; } = "";
    public int TotalHeightMm { get; set; }
    public decimal TotalWeightKg { get; set; }
    public bool RequiresManualPlacement { get; set; }

    public ICollection<PackedPlanElement> Elements { get; set; } = new List<PackedPlanElement>();
}

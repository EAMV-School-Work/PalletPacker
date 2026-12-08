namespace PalletPacker.Core.Entities;

public class PackedPlanElement
{
    public int PackedElementId { get; set; }
    public int PackedPalletId { get; set; }
    public PackedPallet PackedPallet { get; set; } = null!;
    public string ElementId { get; set; } = "";
    public Element Element { get; set; } = null!;

    public string PlacementStatusCode { get; set; } = "Automatic";
    public int? Xmm { get; set; }
    public int? Ymm { get; set; }
    public int? Zmm { get; set; }
    public int? ColumnIndex { get; set; }
    public int? LengthMm { get; set; }
    public int? WidthMm { get; set; }
    public int? HeightMm { get; set; }
    public string? PlacementDirectionCode { get; set; }
    public bool? IsTurned { get; set; }
    public bool? IsLaidDown { get; set; }
}

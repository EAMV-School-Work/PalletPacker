namespace PalletPacker.Core.Entities;

public class UnpackedPlanElement
{
    public int PackingPlanId { get; set; }
    public PackingPlan PackingPlan { get; set; } = null!;
    public string ElementId { get; set; } = "";
    public Element Element { get; set; } = null!;
    public string? Mark { get; set; }
    public string FailureKindCode { get; set; } = "";
    public string Reason { get; set; } = "";
}

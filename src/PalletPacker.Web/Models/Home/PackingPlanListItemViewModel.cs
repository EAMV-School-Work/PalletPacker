namespace PalletPacker.Web.Models.Home;

public sealed record PackingPlanListItemViewModel(
    int PackingPlanId,
    string OrderId,
    DateTime CreatedAt,
    bool IsComplete,
    bool RequiresManualPlacement,
    int PalletCount,
    int ElementCount);

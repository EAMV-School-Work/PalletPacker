namespace PalletPacker.Web.Models.Home;

public sealed class HomeIndexViewModel
{
    public IReadOnlyList<OrderSelectionViewModel> Orders { get; init; } =
        Array.Empty<OrderSelectionViewModel>();

    public OptimizationSettingsViewModel Settings { get; init; } = new();
}

public sealed class OrderSelectionViewModel
{
    public required string Id { get; init; }
    public int ElementCount { get; init; }
    public decimal TotalWeightKg { get; init; }
    public required string SeriesSummary { get; init; }
}

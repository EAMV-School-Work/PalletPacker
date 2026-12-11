namespace PalletPacker.Web.Models.Home;

public sealed class HomeIndexViewModel
{
    public IReadOnlyList<OrderSelectionViewModel> Orders { get; init; } =
        Array.Empty<OrderSelectionViewModel>();

    public OptimizationSettingsViewModel Settings { get; init; } = new();
    public string? SelectedOrderId { get; init; }
    public OrderPackingPlanResultViewModel? GenerationResult { get; init; }
    public int? PackingPlanId { get; init; }
    public DateTime? PackingPlanCreatedAt { get; init; }
    public IReadOnlyList<PackingPlanSettingViewModel> PackingPlanSettings { get; init; } =
        Array.Empty<PackingPlanSettingViewModel>();
}

public sealed class OrderSelectionViewModel
{
    public required string Id { get; init; }
    public int ElementCount { get; init; }
    public decimal TotalWeightKg { get; init; }
}

public sealed class GeneratePackingPlanViewModel
{
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Vælg en ordre først.")]
    public string? SelectedOrderId { get; set; }

    public OptimizationSettingsViewModel Settings { get; set; } = new();
}

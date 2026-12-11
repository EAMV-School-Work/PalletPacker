using System.Globalization;
using PalletPacker.Core.Entities;

namespace PalletPacker.Web.Models.Home;

public sealed record PackingPlanSettingViewModel(string Name, string Value);

public static class SavedPackingPlanSettingsMapper
{
    private static readonly CultureInfo DanishCulture = CultureInfo.GetCultureInfo("da-DK");

    public static IReadOnlyList<PackingPlanSettingViewModel> Map(PackingPlan plan) =>
    [
        Limit("Maks. samlet pallehøjde", plan.MaxPackedPalletHeightMm, "mm"),
        Limit("Maks. pallelængde", plan.MaxPackedPalletLengthMm, "mm"),
        Limit("Maks. samlet pallevægt", plan.MaxPackedPalletWeightKg, "kg"),
        Limit("Min. afstand mellem elementer", plan.MinElementSpacingMm, "mm", "Ikke angivet"),
        Limit("Maks. antal lag", plan.MaxLayers, "lag"),
        Limit("Maks. stablehøjde", plan.MaxStackingHeightMm, "mm"),
        Limit("Maks. vægt for stablet element", plan.MaxStackedElementWeightKg, "kg", "Slået fra"),
        Value("Maks. samlet overmål mellem stablede elementer", plan.MaxTotalStackedElementOverhangPercent, "%"),
        Limit("Maks. vægt oven på et element", plan.MaxStackWeightPercentOfElementOwnWeight, "%", "Slået fra"),
        Limit("Maks. højde/bredde faktor", plan.MaxHeightWidthFactor, "", "Slået fra"),
        Limit("Maks. vægt for vending", plan.MaxRotationWeightKg, "kg", "Slået fra"),
        new PackingPlanSettingViewModel(
            "Tillad vending over maksimal højde",
            plan.AllowRotationAboveMaxHeight ? "Ja" : "Nej")
    ];

    private static PackingPlanSettingViewModel Limit<T>(
        string name,
        T? value,
        string unit,
        string whenUnset = "Ingen grænse")
        where T : struct, IFormattable =>
        new(name, value is T configured ? Value(configured, unit) : whenUnset);

    private static PackingPlanSettingViewModel Value<T>(string name, T value, string unit)
        where T : IFormattable =>
        new(name, Value(value, unit));

    private static string Value<T>(T value, string unit)
        where T : IFormattable
    {
        var formatted = value.ToString("0.##", DanishCulture);
        return string.IsNullOrEmpty(unit) ? formatted : $"{formatted} {unit}";
    }
}

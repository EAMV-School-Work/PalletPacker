namespace PalletPacker.Core.Entities;

public static class PalletTypeCatalog
{
    public const string StandardWood = "wood-standard";
    public const string StandardSteel = "steel-standard";
    public const string AFrame = "a-frame";

    public static IReadOnlyDictionary<string, string> DisplayNames { get; } =
    new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [StandardWood] = "Normal wooden pallet",
        [StandardSteel] = "Normal steel pallet",
        [AFrame] = "A-shaped pallet"
    };

    public static bool IsKnown(string? code)
    {
        return code is not null && DisplayNames.ContainsKey(code);
    }
}

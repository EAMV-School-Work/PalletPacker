using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

public static class PalletEligibility
{
    /// <summary>
    /// Returns active, non-archived pallet definitions allowed for every element in the group.
    /// A mark group cannot be split across pallet types or pallets.
    /// </summary>
    public static IReadOnlyList<PalletDefinition> GetCompatibleDefinitions(
        ElementPackingGroup group,
        IEnumerable<PalletDefinition> palletDefinitions)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(palletDefinitions);

        if (group.Elements.Count == 0)
        {
            return Array.Empty<PalletDefinition>();
        }

        return palletDefinitions
            .Where(definition => definition.IsActive && !definition.IsArchived)
            .Where(definition => group.Elements.All(element =>
                element.AllowedPalletTypes.Any(type =>
                    string.Equals(type.Code, definition.PalletTypeCode, StringComparison.Ordinal))))
            .OrderByDescending(definition => definition.SelectionWeight)
            .ThenBy(definition => definition.Id)
            .ToArray();
    }
}

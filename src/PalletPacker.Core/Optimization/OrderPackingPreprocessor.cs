using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

public static class OrderPackingPreprocessor
{
    public static OrderPackingPreparation Prepare(
        Order order,
        IEnumerable<PalletDefinition> palletDefinitions)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(palletDefinitions);

        var definitions = palletDefinitions.ToArray();
        var units = ElementPackingGroupBuilder.Build(order.Elements)
            .Select(group => PrepareUnit(group, definitions))
            .ToArray();

        return new OrderPackingPreparation(units);
    }

    private static PalletPackingUnit PrepareUnit(
        ElementPackingGroup group,
        IReadOnlyList<PalletDefinition> definitions)
    {
        var eligibleDefinitions = PalletEligibility.GetCompatibleDefinitions(group, definitions);
        var issues = new List<string>();

        if (eligibleDefinitions.Count == 0)
        {
            issues.Add($"No active, unarchived pallet definition is allowed for {DescribeGroup(group)}.");
        }

        foreach (var element in group.Elements)
        {
            if (element.MaxOtherElementsOnPallet < 0)
            {
                issues.Add($"Element {element.Id} has a negative maximum number of other elements on a pallet.");
            }
            else if (group.Elements.Count - 1 > element.MaxOtherElementsOnPallet)
            {
                issues.Add(
                    $"Element {element.Id} cannot share a pallet with every element in {DescribeGroup(group)}.");
            }
        }

        return new PalletPackingUnit(group, eligibleDefinitions, issues);
    }

    private static string DescribeGroup(ElementPackingGroup group)
    {
        var element = group.Elements[0];
        return group.Mark is null
            ? $"element '{element.Id}'"
            : $"element '{element.Id}' with mark '{group.Mark}'";
    }
}

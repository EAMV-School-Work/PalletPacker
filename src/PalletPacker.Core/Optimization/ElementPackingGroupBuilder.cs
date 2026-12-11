using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

public static class ElementPackingGroupBuilder
{
    /// <summary>
    /// Creates one packing group per element. A mark is retained as affinity metadata; it
    /// does not make all elements with that mark an indivisible group.
    /// </summary>
    public static IReadOnlyList<ElementPackingGroup> Build(IEnumerable<Element> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);

        var source = elements.ToArray();
        if (source.Any(element => element is null))
        {
            throw new ArgumentException("Element lists cannot contain null entries.", nameof(elements));
        }

        var groups = new List<ElementPackingGroup>();

        foreach (var element in source.OrderBy(element => element.Id, StringComparer.Ordinal))
        {
            var mark = string.IsNullOrWhiteSpace(element.Mark)
                ? null
                : element.Mark.Trim();
            groups.Add(new ElementPackingGroup(mark, [element]));
        }

        return groups
            .OrderBy(group => group.Mark is null ? 0 : 1)
            .ThenBy(group => group.Mark, StringComparer.Ordinal)
            .ThenBy(group => group.Elements[0].Id, StringComparer.Ordinal)
            .ToArray();
    }
}

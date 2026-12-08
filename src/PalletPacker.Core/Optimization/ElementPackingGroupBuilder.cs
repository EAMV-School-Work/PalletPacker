using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

public static class ElementPackingGroupBuilder
{
    /// <summary>
    /// Groups marked elements by their trimmed, case-sensitive mark. Elements without a
    /// meaningful mark each become their own group.
    /// </summary>
    public static IReadOnlyList<ElementPackingGroup> Build(IEnumerable<Element> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);

        var source = elements.ToArray();
        if (source.Any(element => element is null))
        {
            throw new ArgumentException("Element lists cannot contain null entries.", nameof(elements));
        }

        var markedGroups = new Dictionary<string, List<Element>>(StringComparer.Ordinal);
        var groups = new List<ElementPackingGroup>();

        foreach (var element in source.OrderBy(element => element.Id, StringComparer.Ordinal))
        {
            var mark = string.IsNullOrWhiteSpace(element.Mark)
                ? null
                : element.Mark.Trim();

            if (mark is null)
            {
                groups.Add(new ElementPackingGroup(null, [element]));
                continue;
            }

            if (!markedGroups.TryGetValue(mark, out var markedElements))
            {
                markedElements = [];
                markedGroups.Add(mark, markedElements);
            }

            markedElements.Add(element);
        }

        groups.AddRange(markedGroups
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new ElementPackingGroup(pair.Key, pair.Value)));

        return groups
            .OrderBy(group => group.Mark is null ? 0 : 1)
            .ThenBy(group => group.Mark, StringComparer.Ordinal)
            .ThenBy(group => group.Elements[0].Id, StringComparer.Ordinal)
            .ToArray();
    }
}

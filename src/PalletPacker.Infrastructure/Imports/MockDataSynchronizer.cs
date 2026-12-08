using Microsoft.EntityFrameworkCore;
using PalletPacker.Application.Imports;
using PalletPacker.Core.Entities;
using PalletPacker.Infrastructure.Data;

namespace PalletPacker.Infrastructure.Imports;

public sealed class MockDataSynchronizer
{
    private readonly AppDbContext _dbContext;
    private readonly MockDataJsonLoader _jsonLoader;

    public MockDataSynchronizer(AppDbContext dbContext, MockDataJsonLoader jsonLoader)
    {
        _dbContext = dbContext;
        _jsonLoader = jsonLoader;
    }

    public async Task<bool> SynchronizeAsync(CancellationToken cancellationToken = default)
    {
        var source = await _jsonLoader.LoadAsync(cancellationToken);
        var existingElements = await _dbContext.Elements
            .Include(element => element.AllowedPalletTypes)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var existingOrders = await _dbContext.Orders
            .Include(order => order.Elements)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var sourceElementsById = source.Elements.ToDictionary(element => element.Id, StringComparer.OrdinalIgnoreCase);
        var existingElementsById = existingElements.ToDictionary(element => element.Id, StringComparer.OrdinalIgnoreCase);
        var sourceOrderByElementId = source.Orders
            .SelectMany(order => order.ElementIds.Select(elementId => (ElementId: elementId, OrderId: order.Id)))
            .ToDictionary(pair => pair.ElementId, pair => pair.OrderId, StringComparer.OrdinalIgnoreCase);
        var existingOrderByElementId = existingOrders
            .SelectMany(order => order.Elements.Select(element => (ElementId: element.Id, OrderId: order.Id)))
            .ToDictionary(pair => pair.ElementId, pair => pair.OrderId, StringComparer.OrdinalIgnoreCase);

        var affectedOrderIds = FindAffectedOrders(
            source.Orders,
            existingOrders,
            sourceOrderByElementId,
            existingOrderByElementId,
            sourceElementsById,
            existingElementsById);
        var changedElementIds = FindChangedElementIds(
            sourceOrderByElementId,
            existingOrderByElementId,
            sourceElementsById,
            existingElementsById);

        if (affectedOrderIds.Count == 0 && changedElementIds.Count == 0)
        {
            return false;
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (affectedOrderIds.Count > 0)
        {
            await _dbContext.PackingPlans
                .Where(plan => affectedOrderIds.Contains(plan.OrderId))
                .ExecuteDeleteAsync(cancellationToken);
            await _dbContext.Elements
                .Where(element => affectedOrderIds.Contains(EF.Property<string?>(element, "OrderId")!))
                .ExecuteDeleteAsync(cancellationToken);
            await _dbContext.Orders
                .Where(order => affectedOrderIds.Contains(order.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }

        if (changedElementIds.Count > 0)
        {
            await _dbContext.Elements
                .Where(element => changedElementIds.Contains(element.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }

        // ExecuteDelete bypasses EF's change tracker. Detach any existing instances before
        // reinserting the same IDs (for example during tests or other in-process sync calls).
        _dbContext.ChangeTracker.Clear();

        var palletTypesByCode = await _dbContext.PalletTypes.ToDictionaryAsync(type => type.Code, cancellationToken);
        var elements = source.Elements.Select(item => new Element
        {
            Id = item.Id,
            WeightKg = item.WeightKg,
            HeightMm = item.HeightMm,
            LengthMm = item.LengthMm,
            WidthMm = item.WidthMm,
            Series = item.Series,
            Mark = item.Mark,
            AllowedPalletTypes = item.AllowedPalletTypes.Select(code => palletTypesByCode[code]).ToList(),
            CanRotate = item.CanRotate,
            MaxOtherElementsOnPallet = item.MaxOtherElementsOnPallet
        }).ToDictionary(element => element.Id, StringComparer.OrdinalIgnoreCase);

        var replacementOrders = source.Orders
            .Where(order => affectedOrderIds.Contains(order.Id))
            .Select(item => new Order
            {
                Id = item.Id,
                Elements = item.ElementIds.Select(elementId => elements[elementId]).ToList()
            })
            .ToArray();
        var replacementOrphanElements = source.Elements
            .Where(element => changedElementIds.Contains(element.Id) && !sourceOrderByElementId.ContainsKey(element.Id))
            .Select(element => elements[element.Id])
            .ToArray();

        _dbContext.Orders.AddRange(replacementOrders);
        _dbContext.Elements.AddRange(replacementOrphanElements);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static HashSet<string> FindAffectedOrders(
        IReadOnlyCollection<OrderImportDto> sourceOrders,
        IReadOnlyCollection<Order> existingOrders,
        IReadOnlyDictionary<string, string> sourceOrderByElementId,
        IReadOnlyDictionary<string, string> existingOrderByElementId,
        IReadOnlyDictionary<string, ElementImportDto> sourceElementsById,
        IReadOnlyDictionary<string, Element> existingElementsById)
    {
        var affected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sourceOrdersById = sourceOrders.ToDictionary(order => order.Id, StringComparer.OrdinalIgnoreCase);
        var existingOrdersById = existingOrders.ToDictionary(order => order.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var orderId in sourceOrdersById.Keys.Union(existingOrdersById.Keys, StringComparer.OrdinalIgnoreCase))
        {
            if (!sourceOrdersById.TryGetValue(orderId, out var sourceOrder) ||
                !existingOrdersById.TryGetValue(orderId, out var existingOrder))
            {
                affected.Add(orderId);
                continue;
            }

            var sourceIds = sourceOrder.ElementIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var existingIds = existingOrder.Elements.Select(element => element.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!sourceIds.SetEquals(existingIds) || !string.Equals(sourceOrder.Id, existingOrder.Id, StringComparison.Ordinal))
            {
                affected.Add(sourceOrder.Id);
            }
        }

        foreach (var elementId in sourceElementsById.Keys.Union(existingElementsById.Keys, StringComparer.OrdinalIgnoreCase))
        {
            sourceElementsById.TryGetValue(elementId, out var sourceElement);
            existingElementsById.TryGetValue(elementId, out var existingElement);
            sourceOrderByElementId.TryGetValue(elementId, out var sourceOwner);
            existingOrderByElementId.TryGetValue(elementId, out var existingOwner);

            var matchingOwnership = string.Equals(sourceOwner, existingOwner, StringComparison.OrdinalIgnoreCase);
            var matchingElement = sourceElement is not null && existingElement is not null && ElementsMatch(sourceElement, existingElement);
            if (matchingOwnership && matchingElement)
            {
                continue;
            }

            if (existingOwner is not null) affected.Add(existingOwner);
            if (sourceOwner is not null) affected.Add(sourceOwner);
        }

        return affected;
    }

    private static HashSet<string> FindChangedElementIds(
        IReadOnlyDictionary<string, string> sourceOrderByElementId,
        IReadOnlyDictionary<string, string> existingOrderByElementId,
        IReadOnlyDictionary<string, ElementImportDto> sourceElementsById,
        IReadOnlyDictionary<string, Element> existingElementsById)
    {
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var elementId in sourceElementsById.Keys.Union(existingElementsById.Keys, StringComparer.OrdinalIgnoreCase))
        {
            sourceElementsById.TryGetValue(elementId, out var sourceElement);
            existingElementsById.TryGetValue(elementId, out var existingElement);
            sourceOrderByElementId.TryGetValue(elementId, out var sourceOwner);
            existingOrderByElementId.TryGetValue(elementId, out var existingOwner);

            var matchingOwnership = string.Equals(sourceOwner, existingOwner, StringComparison.OrdinalIgnoreCase);
            var matchingElement = sourceElement is not null && existingElement is not null && ElementsMatch(sourceElement, existingElement);
            if (!matchingOwnership || !matchingElement)
            {
                changed.Add(elementId);
            }
        }

        return changed;
    }

    private static bool ElementsMatch(ElementImportDto source, Element existing)
    {
        return string.Equals(existing.Id, source.Id, StringComparison.Ordinal) &&
               existing.WeightKg == source.WeightKg &&
               existing.HeightMm == source.HeightMm &&
               existing.LengthMm == source.LengthMm &&
               existing.WidthMm == source.WidthMm &&
               string.Equals(existing.Series, source.Series, StringComparison.Ordinal) &&
               string.Equals(existing.Mark, source.Mark, StringComparison.Ordinal) &&
               existing.CanRotate == source.CanRotate &&
               existing.MaxOtherElementsOnPallet == source.MaxOtherElementsOnPallet &&
               source.AllowedPalletTypes.ToHashSet(StringComparer.Ordinal).SetEquals(
                   existing.AllowedPalletTypes.Select(type => type.Code));
    }
}

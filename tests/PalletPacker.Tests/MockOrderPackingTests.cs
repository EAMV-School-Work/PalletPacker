using Microsoft.EntityFrameworkCore;
using PalletPacker.Core.Entities;
using PalletPacker.Core.Optimization;
using PalletPacker.Infrastructure.Imports;

namespace PalletPacker.Tests;

public class MockOrderPackingTests
{
    [Fact]
    public async Task Order001_PacksBothTurnedElementsUprightAndSideBySide()
    {
        var result = await Generate("order-001");

        Assert.True(result.IsComplete);
        var pallet = Assert.Single(result.Pallets);
        Assert.Equal(PalletPlacementDirection.AlongLength, pallet.Direction);
        Assert.Equal(944, pallet.TotalHeightMm);
        Assert.Equal(2, pallet.Elements.Select(element => element.ColumnIndex).Distinct().Count());
        Assert.All(pallet.Elements, element =>
        {
            Assert.True(element.IsTurned);
            Assert.False(element.IsLaidDown);
            Assert.Equal((1200, 40, 800), (element.LengthMm, element.WidthMm, element.HeightMm));
            Assert.Equal(144, element.Ymm);
        });
    }

    [Fact]
    public async Task Order004_PrefersStandingAndLaysDownAnElementWhenItCannotStand()
    {
        var result = await Generate("order-004");

        Assert.True(result.IsComplete);
        Assert.Equal(3, result.Pallets.Count);
        var steel = Assert.Single(result.Pallets, pallet => pallet.PalletTypeCode == PalletTypeCatalog.StandardSteel);
        var laidDown = Assert.Single(steel.Elements);
        Assert.Equal("element-009", laidDown.ElementId);
        Assert.True(laidDown.IsLaidDown);
        Assert.Equal((1100, 700, 500), (laidDown.LengthMm, laidDown.WidthMm, laidDown.HeightMm));
        Assert.Equal(650, steel.TotalHeightMm);

        var frame = Assert.Single(result.Pallets, pallet => pallet.PalletTypeCode == PalletTypeCatalog.AFrame);
        Assert.True(frame.RequiresManualPlacement);
        Assert.Equal(["element-011"], frame.ManualElementIds);
        Assert.Empty(frame.Elements);
        var wood = Assert.Single(result.Pallets, pallet => pallet.PalletTypeCode == PalletTypeCatalog.StandardWood);
        Assert.Equal(2, wood.Elements.Select(element => element.ColumnIndex).Distinct().Count());
    }

    [Fact]
    public async Task Order006_ReportsHeightOrFootprintInsteadOfSpacingForSingleElements()
    {
        var result = await Generate("order-006");

        var pallet = Assert.Single(
            result.Pallets,
            candidate => candidate.PalletTypeCode == PalletTypeCatalog.StandardSteel);
        var placed = Assert.Single(pallet.Elements);
        Assert.Equal("element-020", placed.ElementId);
        Assert.Equal((1180, 580, 780), (placed.LengthMm, placed.WidthMm, placed.HeightMm));
        Assert.Single(result.UnpackedElements);
        Assert.Equal("element-022", Assert.Single(result.UnpackedElements).ElementId);
        var manuallySuggested = result.Pallets
            .Where(pallet => pallet.RequiresManualPlacement)
            .SelectMany(pallet => pallet.ManualElementIds)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(["element-017", "element-018", "element-019", "element-021"], manuallySuggested);
        Assert.Contains(result.UnpackedElements, failure => failure.Kind == PackingFailureKind.PalletHeight ||
                                                           failure.Kind == PackingFailureKind.ColumnLength);
        Assert.DoesNotContain(result.UnpackedElements, failure => failure.Kind == PackingFailureKind.ColumnSpacing);
    }

    private static async Task<OrderPackingPlanResult> Generate(string orderId)
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await new MockDataSynchronizer(database.Context, new MockDataJsonLoader()).SynchronizeAsync();
        var order = await database.Context.Orders
            .Include(item => item.Elements)
            .ThenInclude(element => element.AllowedPalletTypes)
            .SingleAsync(item => item.Id == orderId);

        var definitions = new[]
        {
            Pallet(1, PalletTypeCatalog.StandardWood, 800, 144, 25m),
            Pallet(2, PalletTypeCatalog.StandardSteel, 800, 150, 35m),
            Pallet(3, PalletTypeCatalog.AFrame, 1000, 180, 60m)
        };
        return new OrderPackingPlanGenerator().Generate(order, definitions, new PalletOptimizationSettings());
    }

    private static PalletDefinition Pallet(int id, string type, int width, int height, decimal weight) => new()
    {
        Id = id,
        PalletTypeCode = type,
        LengthMm = 1200,
        WidthMm = width,
        HeightMm = height,
        OwnWeightKg = weight,
        MaxHeightMm = 1800,
        MaxWeightKg = 1000m,
        IsActive = true
    };
}

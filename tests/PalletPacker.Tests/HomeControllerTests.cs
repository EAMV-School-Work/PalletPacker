using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PalletPacker.Core.Entities;
using PalletPacker.Core.Optimization;
using PalletPacker.Web.Controllers;
using PalletPacker.Web.Models.Home;

namespace PalletPacker.Tests;

public class HomeControllerTests
{
    [Fact]
    public async Task Index_ReturnsOrdersSortedWithCorrectSummaries()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        database.Context.Orders.AddRange(
            new Order { Id = "order-b", Elements = [Element("b-1", 10m, "series-b"), Element("b-2", 20m, "series-a"), Element("b-3", 5m, "series-a")] },
            new Order { Id = "order-a" });
        await database.Context.SaveChangesAsync();

        var result = await new HomeController(database.Context, new OrderPackingPlanGenerator()).Index();

        var model = Assert.IsType<HomeIndexViewModel>(
            Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(["order-a", "order-b"], model.Orders.Select(order => order.Id));
        var emptyOrder = model.Orders[0];
        Assert.Equal(0, emptyOrder.ElementCount);
        Assert.Equal(0m, emptyOrder.TotalWeightKg);
        Assert.Equal("", emptyOrder.SeriesSummary);

        var populatedOrder = model.Orders[1];
        Assert.Equal(3, populatedOrder.ElementCount);
        Assert.Equal(35m, populatedOrder.TotalWeightKg);
        Assert.Equal("series-a, series-b", populatedOrder.SeriesSummary);
        Assert.NotNull(model.Settings);
    }

    [Fact]
    public async Task Generate_ReturnsPackingPlanForSelectedOrder()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var wood = new PalletType { Code = "wood", DisplayName = "Wood" };
        database.Context.PalletTypes.Add(wood);
        database.Context.PalletDefinitions.Add(new PalletDefinition
        {
            Name = "Wood standard",
            PalletTypeCode = wood.Code,
            PalletType = wood,
            LengthMm = 1200,
            WidthMm = 1000,
            HeightMm = 150,
            MaxHeightMm = 2000,
            OwnWeightKg = 15m,
            MaxWeightKg = 1000m,
            IsActive = true,
            IsArchived = false,
            AllowedOverhangMm = 0
        });
        database.Context.Orders.Add(new Order
        {
            Id = "order-to-pack",
            Elements =
            [
                new Element
                {
                    Id = "element-to-pack",
                    WeightKg = 20m,
                    HeightMm = 300,
                    LengthMm = 400,
                    WidthMm = 50,
                    Series = "test",
                    CanRotate = true,
                    MaxOtherElementsOnPallet = 0,
                    AllowedPalletTypes = [wood]
                }
            ]
        });
        await database.Context.SaveChangesAsync();

        var controller = new HomeController(database.Context, new OrderPackingPlanGenerator());
        var result = await controller
            .Generate(new GeneratePackingPlanViewModel
            {
                SelectedOrderId = "order-to-pack",
                Settings = new OptimizationSettingsViewModel()
            });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(HomeController.PackingPlan), redirect.ActionName);
        var planId = Assert.IsType<int>(redirect.RouteValues!["id"]);
        var model = Assert.IsType<HomeIndexViewModel>(
            Assert.IsType<ViewResult>(await controller.PackingPlan(planId)).Model);
        Assert.NotNull(model.GenerationResult);
        Assert.True(model.GenerationResult.IsComplete);
        Assert.Single(model.GenerationResult.Pallets);
        Assert.Equal("order-to-pack", model.SelectedOrderId);
    }

    [Fact]
    public async Task Generate_PresentsStackInPackingOrderAndGroupsUnpackedElementsByMark()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var wood = await database.Context.PalletTypes.SingleAsync(type => type.Code == PalletTypeCatalog.StandardWood);
        var steel = await database.Context.PalletTypes.SingleAsync(type => type.Code == PalletTypeCatalog.StandardSteel);
        database.Context.PalletDefinitions.Add(new PalletDefinition
        {
            Name = "Standard træpalle",
            PalletTypeCode = wood.Code,
            PalletType = wood,
            LengthMm = 1200,
            WidthMm = 800,
            HeightMm = 144,
            MaxHeightMm = 1200,
            OwnWeightKg = 25m,
            MaxWeightKg = 1000m,
            IsActive = true
        });

        Element StackElement(string id, decimal weight, int height, int length, int thickness) => new()
        {
            Id = id,
            WeightKg = weight,
            HeightMm = height,
            LengthMm = length,
            WidthMm = thickness,
            Series = "test",
            CanRotate = true,
            MaxOtherElementsOnPallet = 1,
            AllowedPalletTypes = [wood]
        };

        Element SteelElement(string id)
        {
            var element = Element(id, 10m, "test");
            element.Mark = "M-1";
            element.MaxOtherElementsOnPallet = 1;
            element.AllowedPalletTypes = [steel];
            return element;
        }

        database.Context.Orders.Add(new Order
        {
            Id = "packing-instructions",
            Elements =
            [
                StackElement("a-top", 12.5m, 460, 360, 80),
                StackElement("z-base", 14m, 500, 400, 120),
                SteelElement("steel-1"),
                SteelElement("steel-2")
            ]
        });
        await database.Context.SaveChangesAsync();

        var controller = new HomeController(database.Context, new OrderPackingPlanGenerator());
        var result = await controller
            .Generate(new GeneratePackingPlanViewModel
            {
                SelectedOrderId = "packing-instructions",
                Settings = new OptimizationSettingsViewModel { MinElementSpacingMm = 900 }
            });
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        var planId = Assert.IsType<int>(redirect.RouteValues!["id"]);
        var model = Assert.IsType<HomeIndexViewModel>(
            Assert.IsType<ViewResult>(await controller.PackingPlan(planId)).Model);
        var plan = Assert.IsType<OrderPackingPlanResultViewModel>(model.GenerationResult);

        Assert.False(plan.IsComplete);
        Assert.Equal(4, plan.TotalElementCount);
        Assert.Equal(2, plan.PlacedElementCount);
        var pallet = Assert.Single(plan.Pallets);
        var column = Assert.Single(pallet.Columns);
        Assert.Equal(["z-base", "a-top"], column.Elements.Select(element => element.ElementId));
        Assert.Contains("Placér direkte på pallen", column.Elements[0].Instruction);
        Assert.Equal("Vendt 90° i egen flade", column.Elements[1].Orientation);
        Assert.Contains("Placér oven på z-base", column.Elements[1].Instruction);
        Assert.Contains("20 mm væk fra referencekortsiden", column.Elements[1].Instruction);
        Assert.Equal(460, column.Elements[1].LengthMm);
        Assert.Equal(80, column.Elements[1].WidthMm);
        Assert.Equal(360, column.Elements[1].HeightMm);

        var unpacked = Assert.Single(plan.UnpackedGroups);
        Assert.Equal("M-1", unpacked.Mark);
        Assert.Equal(["steel-1", "steel-2"], unpacked.ElementIds);
        Assert.Contains("standard stålpalle", unpacked.Reason);
    }

    private static Element Element(string id, decimal weightKg, string series)
    {
        return new Element
        {
            Id = id,
            WeightKg = weightKg,
            HeightMm = 100,
            LengthMm = 100,
            WidthMm = 100,
            Series = series,
            CanRotate = true,
            MaxOtherElementsOnPallet = 0
        };
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PalletPacker.Core.Entities;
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

        var result = await new HomeController(database.Context).Index();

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

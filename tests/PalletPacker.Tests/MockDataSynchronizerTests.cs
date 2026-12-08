using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PalletPacker.Application.Imports;
using PalletPacker.Core.Entities;
using PalletPacker.Infrastructure.Imports;

namespace PalletPacker.Tests;

public class MockDataSynchronizerTests
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task SynchronizeAsync_ReturnsFalseWhenDatabaseMatchesJson()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        using var directory = new TemporaryDataDirectory();
        var element = TestDataFactory.ElementImport();
        var order = TestDataFactory.OrderImport();
        await SeedOrderAsync(database.Context, order.Id, element.Id);
        await WriteInputAsync(directory, [element], [order]);

        var synchronizer = new MockDataSynchronizer(
            database.Context,
            new MockDataJsonLoader(directory.Path));

        var wasUpdated = await synchronizer.SynchronizeAsync();

        Assert.False(wasUpdated);
        Assert.Single(await database.Context.Elements.ToListAsync());
        Assert.Single(await database.Context.Orders.ToListAsync());
    }

    [Fact]
    public async Task SynchronizeAsync_ReplacesDifferentDataAndPreservesPalletDefinitions()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        using var directory = new TemporaryDataDirectory();
        await SeedOrderAsync(database.Context, "old-order", "old-element");

        var palletType = await database.Context.PalletTypes
            .SingleAsync(type => type.Code == PalletTypeCatalog.StandardWood);
        var palletDefinition = TestDataFactory.PalletDefinition();
        palletDefinition.PalletType = palletType;
        database.Context.PalletDefinitions.Add(palletDefinition);
        await database.Context.SaveChangesAsync();

        var element = TestDataFactory.ElementImport(
            id: "new-element",
            weightKg: 42m);
        var order = TestDataFactory.OrderImport(
            id: "new-order",
            elementIds: ["new-element"]);
        await WriteInputAsync(directory, [element], [order]);

        var synchronizer = new MockDataSynchronizer(
            database.Context,
            new MockDataJsonLoader(directory.Path));

        var wasUpdated = await synchronizer.SynchronizeAsync();

        database.Context.ChangeTracker.Clear();
        Assert.True(wasUpdated);
        var savedElements = await database.Context.Elements
            .Include(item => item.AllowedPalletTypes)
            .ToListAsync();
        var savedOrders = await database.Context.Orders
            .Include(item => item.Elements)
            .ToListAsync();

        var savedElement = Assert.Single(savedElements);
        Assert.Equal("new-element", savedElement.Id);
        Assert.Equal(42m, savedElement.WeightKg);
        Assert.Single(savedElement.AllowedPalletTypes);
        Assert.Equal("new-order", Assert.Single(savedOrders).Id);
        Assert.Equal("new-element", Assert.Single(savedOrders[0].Elements).Id);
        Assert.Single(await database.Context.PalletDefinitions.ToListAsync());
    }

    [Fact]
    public async Task SynchronizeAsync_DeletesPlansOnlyForOrdersWhoseSourceDataChanged()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        using var directory = new TemporaryDataDirectory();
        await SeedOrderAsync(database.Context, "order-001", "element-001");
        await SeedOrderAsync(database.Context, "order-002", "element-002");
        database.Context.PackingPlans.AddRange(
            new PackingPlan
            {
                OrderId = "order-001",
                CreatedAt = DateTime.UtcNow,
                IsComplete = true,
                MaxTotalStackedElementOverhangPercent = 5m
            },
            new PackingPlan
            {
                OrderId = "order-002",
                CreatedAt = DateTime.UtcNow,
                IsComplete = true,
                MaxTotalStackedElementOverhangPercent = 5m
            });
        await database.Context.SaveChangesAsync();

        await WriteInputAsync(
            directory,
            [
                TestDataFactory.ElementImport(id: "element-001", weightKg: 26m),
                TestDataFactory.ElementImport(id: "element-002")
            ],
            [
                TestDataFactory.OrderImport("order-001", ["element-001"]),
                TestDataFactory.OrderImport("order-002", ["element-002"])
            ]);

        var synchronizer = new MockDataSynchronizer(
            database.Context,
            new MockDataJsonLoader(directory.Path));

        var wasUpdated = await synchronizer.SynchronizeAsync();

        database.Context.ChangeTracker.Clear();
        Assert.True(wasUpdated);
        Assert.Equal(
            ["order-002"],
            await database.Context.PackingPlans.Select(plan => plan.OrderId).ToListAsync());
        Assert.Equal(26m, await database.Context.Elements
            .Where(element => element.Id == "element-001")
            .Select(element => element.WeightKg)
            .SingleAsync());
        Assert.Equal(25m, await database.Context.Elements
            .Where(element => element.Id == "element-002")
            .Select(element => element.WeightKg)
            .SingleAsync());
    }

    [Fact]
    public async Task SynchronizeAsync_RollsBackIfReplacementSaveFails()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        using var directory = new TemporaryDataDirectory();
        await SeedOrderAsync(database.Context, "old-order", "old-element");
        await WriteInputAsync(
            directory,
            [TestDataFactory.ElementImport(id: "new-element")],
            [TestDataFactory.OrderImport("new-order", ["new-element"])]);
        await database.Context.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER FailElementInsert BEFORE INSERT ON Elements " +
            "BEGIN SELECT RAISE(ABORT, 'forced insert failure'); END;");

        var synchronizer = new MockDataSynchronizer(
            database.Context,
            new MockDataJsonLoader(directory.Path));

        await Assert.ThrowsAsync<DbUpdateException>(
            () => synchronizer.SynchronizeAsync());

        database.Context.ChangeTracker.Clear();
        Assert.Equal("old-element", Assert.Single(
            await database.Context.Elements.Select(item => item.Id).ToListAsync()));
        Assert.Equal("old-order", Assert.Single(
            await database.Context.Orders.Select(item => item.Id).ToListAsync()));
    }

    [Fact]
    public async Task SynchronizeAsync_LeavesDatabaseUntouchedWhenSourceIsInvalid()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        using var directory = new TemporaryDataDirectory();
        await SeedOrderAsync(database.Context, "old-order", "old-element");
        await WriteInputAsync(
            directory,
            [TestDataFactory.ElementImport()],
            [TestDataFactory.OrderImport(elementIds: ["missing-element"])]);

        var synchronizer = new MockDataSynchronizer(
            database.Context,
            new MockDataJsonLoader(directory.Path));

        await Assert.ThrowsAsync<InvalidDataException>(
            () => synchronizer.SynchronizeAsync());

        Assert.Equal("old-element", Assert.Single(
            await database.Context.Elements.Select(item => item.Id).ToListAsync()));
        Assert.Equal("old-order", Assert.Single(
            await database.Context.Orders.Select(item => item.Id).ToListAsync()));
    }

    private static async Task SeedOrderAsync(
        PalletPacker.Infrastructure.Data.AppDbContext db,
        string orderId,
        string elementId)
    {
        var palletType = await db.PalletTypes
            .SingleAsync(type => type.Code == PalletTypeCatalog.StandardWood);
        var element = new Element
        {
            Id = elementId,
            WeightKg = 25m,
            HeightMm = 100,
            LengthMm = 100,
            WidthMm = 100,
            Series = "series-1",
            CanRotate = true,
            MaxOtherElementsOnPallet = 0,
            AllowedPalletTypes = [palletType]
        };
        var order = new Order
        {
            Id = orderId,
            Elements = [element]
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();
    }

    private static async Task WriteInputAsync(
        TemporaryDataDirectory directory,
        List<ElementImportDto> elements,
        List<OrderImportDto> orders)
    {
        await directory.WriteAsync(
            "mock-elements.json",
            JsonSerializer.Serialize(elements, JsonOptions));
        await directory.WriteAsync(
            "mock-orders.json",
            JsonSerializer.Serialize(orders, JsonOptions));
    }
}

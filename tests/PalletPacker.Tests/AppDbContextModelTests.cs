using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PalletPacker.Core.Entities;

namespace PalletPacker.Tests;

public class AppDbContextModelTests
{
    [Fact]
    public async Task Model_MapsAllowedPalletTypesAsManyToManyJoinTable()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var joinEntity = database.Context.Model.GetEntityTypes()
            .Single(entity => entity.GetTableName() == "ElementAllowedPalletTypes");

        Assert.Equal(
            ["ElementId", "PalletTypeCode"],
            joinEntity.FindPrimaryKey()!.Properties.Select(property => property.Name));
        Assert.Equal(2, joinEntity.GetForeignKeys().Count());
    }

    [Fact]
    public async Task Model_SeedsAllPalletTypeCatalogEntries()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var model = database.Context.GetService<IDesignTimeModel>().Model;
        var seededCodes = model
            .FindEntityType(typeof(PalletType))!
            .GetSeedData()
            .Select(values => (string)values[nameof(PalletType.Code)]!)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(
            PalletTypeCatalog.DisplayNames.Keys.ToHashSet(StringComparer.Ordinal),
            seededCodes);
    }

    [Fact]
    public async Task Model_UsesTwoDecimalPlacesForWeightProperties()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var entity = database.Context.Model.FindEntityType(typeof(PalletDefinition))!;

        AssertPrecision(entity, nameof(PalletDefinition.OwnWeightKg));
        AssertPrecision(entity, nameof(PalletDefinition.MaxWeightKg));
        AssertPrecision(entity, nameof(PalletDefinition.SelectionWeight));

        var element = database.Context.Model.FindEntityType(typeof(Element))!;
        AssertPrecision(element, nameof(Element.WeightKg));
    }

    [Fact]
    public async Task Model_RestrictsDeletingPalletTypeWithDefinitions()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var foreignKey = database.Context.Model
            .FindEntityType(typeof(PalletDefinition))!
            .GetForeignKeys()
            .Single(key => key.PrincipalEntityType.ClrType == typeof(PalletType));

        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
    }

    [Fact]
    public async Task Model_MapsOrderToManyElements()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var element = database.Context.Model.FindEntityType(typeof(Element))!;
        var foreignKey = element.GetForeignKeys()
            .Single(key => key.PrincipalEntityType.ClrType == typeof(Order));

        Assert.Single(foreignKey.Properties);
        Assert.Equal("OrderId", foreignKey.Properties[0].Name);
    }

    private static void AssertPrecision(IEntityType entity, string propertyName)
    {
        var property = entity.FindProperty(propertyName)!;
        Assert.Equal(10, property.GetPrecision());
        Assert.Equal(2, property.GetScale());
    }
}

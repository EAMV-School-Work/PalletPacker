using PalletPacker.Core.Entities;

namespace PalletPacker.Tests;

public class PalletTypeCatalogTests
{
    [Theory]
    [InlineData(PalletTypeCatalog.StandardWood, true)]
    [InlineData(PalletTypeCatalog.StandardSteel, true)]
    [InlineData(PalletTypeCatalog.AFrame, true)]
    [InlineData("unknown-type", false)]
    [InlineData("WOOD-STANDARD", false)]
    [InlineData(null, false)]
    public void IsKnown_ReturnsWhetherCodeExists(
        string? code,
        bool expected)
    {
        var result = PalletTypeCatalog.IsKnown(code);

        Assert.Equal(expected, result);
    }
}

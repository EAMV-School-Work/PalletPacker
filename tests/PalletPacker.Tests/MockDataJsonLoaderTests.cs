using System.Text.Json;
using PalletPacker.Infrastructure.Imports;

namespace PalletPacker.Tests;

public class MockDataJsonLoaderTests
{
    [Fact]
    public async Task LoadAsync_ReadsAndValidatesBothJsonFiles()
    {
        using var directory = new TemporaryDataDirectory();
        await WriteValidFilesAsync(directory);

        var loader = new MockDataJsonLoader(directory.Path);

        var result = await loader.LoadAsync();

        Assert.Single(result.Elements);
        Assert.Single(result.Orders);
        Assert.Equal("element-1", result.Elements[0].Id);
        Assert.Equal("order-1", result.Orders[0].Id);
    }

    [Fact]
    public async Task LoadAsync_ThrowsWhenJsonSyntaxIsInvalid()
    {
        using var directory = new TemporaryDataDirectory();
        await directory.WriteAsync("mock-elements.json", "not json");
        await directory.WriteAsync("mock-orders.json", "[]");

        var loader = new MockDataJsonLoader(directory.Path);

        await Assert.ThrowsAsync<JsonException>(() => loader.LoadAsync());
    }

    [Fact]
    public async Task LoadAsync_ThrowsWhenAFileIsMissing()
    {
        using var directory = new TemporaryDataDirectory();
        await directory.WriteAsync("mock-elements.json", "[]");

        var loader = new MockDataJsonLoader(directory.Path);

        await Assert.ThrowsAsync<FileNotFoundException>(() => loader.LoadAsync());
    }

    [Fact]
    public async Task LoadAsync_RejectsInvalidDeserializedData()
    {
        using var directory = new TemporaryDataDirectory();
        await directory.WriteAsync(
            "mock-elements.json",
            """[{"id":"element-1","weightKg":25,"heightMm":100,"lengthMm":100,"widthMm":100,"series":"series-1","allowedPalletTypes":["unknown-type"],"canRotate":true,"maxOtherElementsOnPallet":0}]""");
        await directory.WriteAsync(
            "mock-orders.json",
            """[{"id":"order-1","elementIds":["element-1"]}]""");

        var loader = new MockDataJsonLoader(directory.Path);

        await Assert.ThrowsAsync<InvalidDataException>(() => loader.LoadAsync());
    }

    private static async Task WriteValidFilesAsync(TemporaryDataDirectory directory)
    {
        await directory.WriteAsync(
            "mock-elements.json",
            """[{"id":"element-1","weightKg":25,"heightMm":100,"lengthMm":100,"widthMm":100,"series":"series-1","allowedPalletTypes":["wood-standard"],"canRotate":true,"maxOtherElementsOnPallet":0}]""");
        await directory.WriteAsync(
            "mock-orders.json",
            """[{"id":"order-1","elementIds":["element-1"]}]""");
    }
}

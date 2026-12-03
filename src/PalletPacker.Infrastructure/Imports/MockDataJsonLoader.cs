using System.Text.Json;
using PalletPacker.Application.Imports;
using PalletPacker.Core.Entities;

namespace PalletPacker.Infrastructure.Imports;

public sealed class MockDataJsonLoader
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);
    private readonly string _dataDirectory;

    public MockDataJsonLoader(string? dataDirectory = null)
    {
        _dataDirectory = dataDirectory ?? AppContext.BaseDirectory;
    }

    public async Task<(
        List<ElementImportDto> Elements,
        List<OrderImportDto> Orders)> LoadAsync(
            CancellationToken cancellationToken = default)
    {
        var elementsPath = Path.Combine(
            _dataDirectory,
            "mock-elements.json");

        var ordersPath = Path.Combine(
            _dataDirectory,
            "mock-orders.json");

        var elementsJson = await File.ReadAllTextAsync(
            elementsPath,
            cancellationToken);

        var ordersJson = await File.ReadAllTextAsync(
            ordersPath,
            cancellationToken);

        var elements =
            JsonSerializer.Deserialize<List<ElementImportDto>>(
                elementsJson,
                JsonOptions)
            ?? throw new InvalidDataException(
                "mock-elements.json must contain a JSON array.");

        var orders =
            JsonSerializer.Deserialize<List<OrderImportDto>>(
                ordersJson,
                JsonOptions)
            ?? throw new InvalidDataException(
                "mock-orders.json must contain a JSON array.");

        MockDataValidator.Validate(elements, orders);
        return (elements, orders);
    }
}

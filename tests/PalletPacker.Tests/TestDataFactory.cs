using PalletPacker.Application.Imports;
using PalletPacker.Core.Entities;

namespace PalletPacker.Tests;

internal static class TestDataFactory
{
    public static ElementImportDto ElementImport(
        string id = "element-1",
        decimal weightKg = 25m,
        int heightMm = 100,
        int lengthMm = 100,
        int widthMm = 100,
        string series = "series-1",
        List<string>? allowedPalletTypes = null,
        int maxOtherElementsOnPallet = 0,
        bool useNullAllowedPalletTypes = false)
    {
        return new ElementImportDto
        {
            Id = id,
            WeightKg = weightKg,
            HeightMm = heightMm,
            LengthMm = lengthMm,
            WidthMm = widthMm,
            Series = series,
            AllowedPalletTypes = useNullAllowedPalletTypes
                ? null!
                : allowedPalletTypes ?? [PalletTypeCatalog.StandardWood],
            CanRotate = true,
            MaxOtherElementsOnPallet = maxOtherElementsOnPallet
        };
    }

    public static OrderImportDto OrderImport(
        string id = "order-1",
        List<string>? elementIds = null)
    {
        return new OrderImportDto
        {
            Id = id,
            ElementIds = elementIds ?? ["element-1"]
        };
    }

    public static Element Element(
        string id = "element-1",
        string palletTypeCode = PalletTypeCatalog.StandardWood,
        decimal weightKg = 25m,
        string series = "series-1")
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
            MaxOtherElementsOnPallet = 1,
            AllowedPalletTypes =
            [
                new PalletType
                {
                    Code = palletTypeCode,
                    DisplayName = PalletTypeCatalog.DisplayNames[palletTypeCode]
                }
            ]
        };
    }

    public static PalletDefinition PalletDefinition(
        string name = "Test pallet",
        string palletTypeCode = PalletTypeCatalog.StandardWood)
    {
        return new PalletDefinition
        {
            Name = name,
            PalletTypeCode = palletTypeCode,
            LengthMm = 1200,
            WidthMm = 800,
            HeightMm = 144,
            OwnWeightKg = 25m,
            MaxWeightKg = 500m,
            MaxHeightMm = 2000,
            AllowedOverhangMm = 0,
            SelectionWeight = 1m,
            IsActive = true,
            IsArchived = false
        };
    }
}

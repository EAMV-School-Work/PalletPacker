using System.Globalization;
using PalletPacker.Application.Imports;
using PalletPacker.Infrastructure.Imports;

namespace PalletPacker.Tests;

public class MockDataValidatorTests
{
    [Fact]
    public void Validate_AcceptsValidDataAndEmptyDatasets()
    {
        MockDataValidator.Validate(
            [TestDataFactory.ElementImport()],
            [TestDataFactory.OrderImport()]);

        MockDataValidator.Validate([], []);
    }

    [Fact]
    public void Validate_AcceptsMaximumElementIdLength()
    {
        var element = TestDataFactory.ElementImport(id: new string('e', 450));

        MockDataValidator.Validate([element], []);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("too-long")]
    public void Validate_RejectsInvalidElementIds(string id)
    {
        var invalidId = id == "too-long" ? new string('e', 451) : id;

        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport(id: invalidId)],
                []));
    }

    [Fact]
    public void Validate_RejectsDuplicateElementIdsIgnoringCase()
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [
                    TestDataFactory.ElementImport(id: "element-1"),
                    TestDataFactory.ElementImport(id: "ELEMENT-1")
                ],
                []));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    [InlineData("100000000")]
    [InlineData("1.234")]
    public void Validate_RejectsInvalidElementWeights(string value)
    {
        var weight = decimal.Parse(value, CultureInfo.InvariantCulture);

        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport(weightKg: weight)],
                []));
    }

    [Fact]
    public void Validate_AcceptsMaximumWeightWithTwoDecimals()
    {
        MockDataValidator.Validate(
            [TestDataFactory.ElementImport(weightKg: 99_999_999.99m)],
            []);
    }

    [Theory]
    [InlineData("height")]
    [InlineData("length")]
    [InlineData("width")]
    public void Validate_RejectsNonPositiveDimensions(string dimension)
    {
        var element = dimension switch
        {
            "height" => TestDataFactory.ElementImport(heightMm: 0),
            "length" => TestDataFactory.ElementImport(lengthMm: 0),
            "width" => TestDataFactory.ElementImport(widthMm: 0),
            _ => throw new ArgumentOutOfRangeException(nameof(dimension))
        };

        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate([element], []));
    }

    [Fact]
    public void Validate_RejectsNegativeMaximumOtherElements()
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport(maxOtherElementsOnPallet: -1)],
                []));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_RejectsMissingSeries(string series)
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport(series: series)],
                []));
    }

    [Fact]
    public void Validate_RejectsElementWithoutAllowedPalletTypes()
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport(allowedPalletTypes: [])],
                []));
    }

    [Fact]
    public void Validate_RejectsNullAllowedPalletTypes()
    {
        var element = TestDataFactory.ElementImport(useNullAllowedPalletTypes: true);

        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate([element], []));
    }

    [Fact]
    public void Validate_RejectsUnknownPalletType()
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport(allowedPalletTypes: ["unknown-type"])],
                []));
    }

    [Fact]
    public void Validate_RejectsDuplicatePalletTypeCodes()
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport(
                    allowedPalletTypes:
                    [
                        PalletPacker.Core.Entities.PalletTypeCatalog.StandardWood,
                        PalletPacker.Core.Entities.PalletTypeCatalog.StandardWood
                    ])],
                []));
    }

    [Fact]
    public void Validate_AcceptsMaximumOrderIdLength()
    {
        MockDataValidator.Validate(
            [TestDataFactory.ElementImport()],
            [TestDataFactory.OrderImport(id: new string('o', 450))]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("too-long")]
    public void Validate_RejectsInvalidOrderIds(string id)
    {
        var invalidId = id == "too-long" ? new string('o', 451) : id;

        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport()],
                [TestDataFactory.OrderImport(id: invalidId)]));
    }

    [Fact]
    public void Validate_RejectsDuplicateOrderIdsIgnoringCase()
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport()],
                [
                    TestDataFactory.OrderImport(id: "order-1"),
                    TestDataFactory.OrderImport(id: "ORDER-1", elementIds: [])
                ]));
    }

    [Fact]
    public void Validate_RejectsNullElementReferences()
    {
        var order = new OrderImportDto
        {
            Id = "order-1",
            ElementIds = null!
        };

        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate([TestDataFactory.ElementImport()], [order]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_RejectsEmptyElementReferences(string elementId)
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport()],
                [TestDataFactory.OrderImport(elementIds: [elementId])]));
    }

    [Fact]
    public void Validate_RejectsUnknownElementReference()
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport()],
                [TestDataFactory.OrderImport(elementIds: ["missing-element"])]));
    }

    [Fact]
    public void Validate_RejectsDuplicateElementReferenceWithinOrderIgnoringCase()
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport()],
                [TestDataFactory.OrderImport(
                    elementIds: ["element-1", "ELEMENT-1"])]));
    }

    [Fact]
    public void Validate_RejectsElementAssignedToMultipleOrders()
    {
        Assert.Throws<InvalidDataException>(() =>
            MockDataValidator.Validate(
                [TestDataFactory.ElementImport()],
                [
                    TestDataFactory.OrderImport(id: "order-1"),
                    TestDataFactory.OrderImport(id: "order-2")
                ]));
    }
}

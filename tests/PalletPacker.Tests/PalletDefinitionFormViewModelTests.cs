using System.ComponentModel.DataAnnotations;
using System.Globalization;
using PalletPacker.Web.Models.PalletDefinitions;

namespace PalletPacker.Tests;

public class PalletDefinitionFormViewModelTests
{
    [Fact]
    public void Validate_AcceptsValidInput()
    {
        var input = ValidInput();

        Assert.Empty(Validate(input));
    }

    [Theory]
    [InlineData("name")]
    [InlineData("pallet-type")]
    public void Validate_RejectsMissingRequiredValues(string field)
    {
        var input = ValidInput();
        if (field == "name")
        {
            input.Name = " ";
        }
        else
        {
            input.PalletTypeCode = "";
        }

        Assert.NotEmpty(Validate(input));
    }

    [Theory]
    [InlineData("length")]
    [InlineData("width")]
    [InlineData("height")]
    public void Validate_RejectsNonPositiveDimensions(string dimension)
    {
        var input = ValidInput();
        switch (dimension)
        {
            case "length": input.LengthMm = 0; break;
            case "width": input.WidthMm = 0; break;
            case "height": input.HeightMm = 0; break;
        }

        Assert.NotEmpty(Validate(input));
    }

    [Fact]
    public void Validate_AcceptsMinimumPositiveDimensions()
    {
        var input = ValidInput();
        input.LengthMm = 1;
        input.WidthMm = 1;
        input.HeightMm = 1;

        Assert.Empty(Validate(input));
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("100000000")]
    public void Validate_RejectsOwnWeightOutsideAllowedRange(string value)
    {
        var input = ValidInput();
        input.OwnWeightKg = decimal.Parse(value, CultureInfo.InvariantCulture);

        Assert.NotEmpty(Validate(input));
    }

    [Fact]
    public void Validate_AcceptsZeroOwnWeight()
    {
        var input = ValidInput();
        input.OwnWeightKg = 0m;

        Assert.Empty(Validate(input));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    [InlineData("100000000")]
    public void Validate_RejectsMaximumWeightOutsideAllowedRange(string value)
    {
        var input = ValidInput();
        input.MaxWeightKg = decimal.Parse(value, CultureInfo.InvariantCulture);

        Assert.NotEmpty(Validate(input));
    }

    [Fact]
    public void Validate_AcceptsMinimumMaximumWeight()
    {
        var input = ValidInput();
        input.MaxWeightKg = 0.01m;

        Assert.Empty(Validate(input));
    }

    [Fact]
    public void Validate_RejectsNonPositiveMaximumHeight()
    {
        var input = ValidInput();
        input.MaxHeightMm = 0;

        Assert.NotEmpty(Validate(input));
    }

    [Fact]
    public void Validate_RejectsMaximumTotalHeightBelowPalletDeckHeight()
    {
        var input = ValidInput();
        input.HeightMm = 150;
        input.MaxHeightMm = 149;

        Assert.Contains(Validate(input), error => error.MemberNames.Contains(nameof(input.MaxHeightMm)));
    }

    [Fact]
    public void Validate_RejectsNegativeOverhang()
    {
        var input = ValidInput();
        input.AllowedOverhangMm = -1;

        Assert.NotEmpty(Validate(input));
    }

    [Fact]
    public void Validate_AcceptsZeroOverhang()
    {
        var input = ValidInput();
        input.AllowedOverhangMm = 0;

        Assert.Empty(Validate(input));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    public void Validate_RejectsNonPositiveSelectionWeight(string value)
    {
        var input = ValidInput();
        input.SelectionWeight = decimal.Parse(value, CultureInfo.InvariantCulture);

        Assert.NotEmpty(Validate(input));
    }

    [Fact]
    public void Validate_AcceptsMinimumPositiveSelectionWeight()
    {
        var input = ValidInput();
        input.SelectionWeight = 0.01m;

        Assert.Empty(Validate(input));
    }

    private static List<ValidationResult> Validate(PalletDefinitionFormViewModel input)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(
            input,
            new ValidationContext(input),
            results,
            validateAllProperties: true);

        return results;
    }

    private static PalletDefinitionFormViewModel ValidInput()
    {
        return new PalletDefinitionFormViewModel
        {
            Name = "Test pallet",
            PalletTypeCode = "wood-standard",
            LengthMm = 1200,
            WidthMm = 800,
            HeightMm = 144,
            OwnWeightKg = 25m,
            MaxWeightKg = 500m,
            MaxHeightMm = 2000,
            AllowedOverhangMm = 0,
            SelectionWeight = 1m,
            IsActive = true
        };
    }
}

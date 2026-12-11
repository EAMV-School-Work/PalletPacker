using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace PalletPacker.Web.Models.PalletDefinitions;

public class PalletDefinitionFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Angiv et navn.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Angiv en palletype.")]
    public string PalletTypeCode { get; set; } = "";

    public List<SelectListItem> PalletTypeOptions { get; set; } = [];

    [Range(1, int.MaxValue, ErrorMessage = "Målet skal være mindst 1 mm.")]
    public int LengthMm { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Målet skal være mindst 1 mm.")]
    public int WidthMm { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Målet skal være mindst 1 mm.")]
    public int HeightMm { get; set; }

    [Range(typeof(decimal), "0", "99999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Egenvægten skal være mellem 0 og 99.999.999,99 kg.")]
    public decimal OwnWeightKg { get; set; }

    [Range(typeof(decimal), "0.01", "99999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Maksimal vægt skal være større end 0 kg.")]
    public decimal MaxWeightKg { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Maks. højde skal være mindst 1 mm.")]
    public int MaxHeightMm { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Overmål må ikke være negativt.")]
    public int AllowedOverhangMm { get; set; }

    [Range(typeof(decimal), "0.01", "99999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Vægtningen skal være større end 0.")]
    public decimal SelectionWeight { get; set; } = 1.00m;

    public bool IsActive { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HeightMm > 0 && MaxHeightMm > 0 && MaxHeightMm < HeightMm)
        {
            yield return new ValidationResult(
                "Maksimal samlet pallehøjde skal mindst svare til pallens egen højde.",
                [nameof(MaxHeightMm)]);
        }
    }
}

using PalletPacker.Core.Entities;
using PalletPacker.Core.Optimization;

namespace PalletPacker.Web.Models.Home;

internal static class PackingPlanPersistenceMapper
{
    public static PackingPlan Create(
        OrderPackingPlanResult planResult,
        OrderPackingPlanResultViewModel displayResult,
        IReadOnlyDictionary<int, PalletDefinition> palletDefinitions,
        PalletOptimizationSettings settings)
    {
        var reasonsByElementId = displayResult.UnpackedGroups
            .SelectMany(group => group.Elements.Select(element => (element.ElementId, group.Reason)))
            .ToDictionary(item => item.ElementId, item => item.Reason, StringComparer.Ordinal);

        var plan = new PackingPlan
        {
            OrderId = planResult.OrderId,
            CreatedAt = DateTime.UtcNow,
            IsComplete = planResult.IsComplete,
            MaxPackedPalletHeightMm = settings.MaxPackedPalletHeightMm,
            MaxPackedPalletLengthMm = settings.MaxPackedPalletLengthMm,
            MaxPackedPalletWeightKg = settings.MaxPackedPalletWeightKg,
            MinElementSpacingMm = settings.MinElementSpacingMm,
            MaxLayers = settings.MaxLayers,
            MaxStackingHeightMm = settings.MaxStackingHeightMm,
            MaxStackedElementWeightKg = settings.MaxStackedElementWeightKg,
            MaxTotalStackedElementOverhangPercent = settings.MaxTotalStackedElementOverhangPercent,
            MaxStackWeightPercentOfElementOwnWeight = settings.MaxStackWeightPercentOfElementOwnWeight,
            MaxHeightWidthFactor = settings.MaxHeightWidthFactor,
            MaxRotationWeightKg = settings.MaxRotationWeightKg,
            AllowRotationAboveMaxHeight = settings.AllowRotationAboveMaxHeight
        };

        foreach (var palletResult in planResult.Pallets)
        {
            var definition = palletDefinitions[palletResult.PalletDefinitionId];
            var pallet = new PackedPallet
            {
                PackingPlan = plan,
                PalletDefinitionId = definition.Id,
                SequenceNumber = palletResult.SequenceNumber,
                PalletDefinitionName = definition.Name,
                PalletTypeCode = definition.PalletTypeCode,
                PalletTypeDisplayName = definition.PalletType.DisplayName,
                PalletLengthMm = definition.LengthMm,
                PalletWidthMm = definition.WidthMm,
                PalletHeightMm = definition.HeightMm,
                PalletOwnWeightKg = definition.OwnWeightKg,
                PlacementDirectionCode = palletResult.Direction.ToString(),
                TotalHeightMm = palletResult.TotalHeightMm,
                TotalWeightKg = palletResult.TotalWeightKg,
                RequiresManualPlacement = palletResult.RequiresManualPlacement
            };

            foreach (var element in palletResult.Elements)
            {
                pallet.Elements.Add(new PackedPlanElement
                {
                    PackedPallet = pallet,
                    ElementId = element.ElementId,
                    PlacementStatusCode = "Automatic",
                    Xmm = element.Xmm,
                    Ymm = element.Ymm,
                    Zmm = element.Zmm,
                    ColumnIndex = element.ColumnIndex,
                    LengthMm = element.LengthMm,
                    WidthMm = element.WidthMm,
                    HeightMm = element.HeightMm,
                    PlacementDirectionCode = element.PlacementDirectionCode,
                    IsTurned = element.IsTurned,
                    IsLaidDown = element.IsLaidDown
                });
            }

            foreach (var elementId in palletResult.ManualElementIds)
            {
                pallet.Elements.Add(new PackedPlanElement
                {
                    PackedPallet = pallet,
                    ElementId = elementId,
                    PlacementStatusCode = "Manual"
                });
            }

            plan.Pallets.Add(pallet);
        }

        foreach (var failure in planResult.UnpackedElements)
        {
            plan.UnpackedElements.Add(new UnpackedPlanElement
            {
                PackingPlan = plan,
                ElementId = failure.ElementId,
                Mark = failure.Mark,
                FailureKindCode = failure.Kind.ToString(),
                Reason = reasonsByElementId[failure.ElementId]
            });
        }

        return plan;
    }
}

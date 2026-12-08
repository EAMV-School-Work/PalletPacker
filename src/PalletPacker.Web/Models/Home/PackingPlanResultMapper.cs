using PalletPacker.Core.Entities;
using PalletPacker.Core.Optimization;

namespace PalletPacker.Web.Models.Home;

internal static class PackingPlanResultMapper
{
    public static OrderPackingPlanResultViewModel Map(PackingPlan plan)
    {
        var pallets = plan.Pallets
            .OrderBy(pallet => pallet.SequenceNumber)
            .Select(pallet => MapPallet(new PackedPalletPlan(
                pallet.SequenceNumber,
                pallet.PalletDefinitionId,
                pallet.PalletDefinitionName,
                pallet.PalletTypeCode,
                Enum.Parse<PalletPlacementDirection>(pallet.PlacementDirectionCode),
                pallet.TotalHeightMm,
                pallet.TotalWeightKg,
                pallet.Elements
                    .Where(element => element.PlacementStatusCode == "Automatic")
                    .OrderBy(element => element.ColumnIndex)
                    .ThenBy(element => element.Ymm)
                    .Select(element => new PackedElementPlacement(
                        element.ElementId,
                        element.Xmm!.Value,
                        element.Ymm!.Value,
                        element.Zmm!.Value,
                        element.PlacementDirectionCode!,
                        element.IsTurned!.Value,
                        element.IsLaidDown!.Value)
                    {
                        ColumnIndex = element.ColumnIndex!.Value,
                        LengthMm = element.LengthMm!.Value,
                        WidthMm = element.WidthMm!.Value,
                        HeightMm = element.HeightMm!.Value
                    })
                    .ToArray())
            {
                RequiresManualPlacement = pallet.RequiresManualPlacement,
                ManualElementIds = pallet.Elements
                    .Where(element => element.PlacementStatusCode == "Manual")
                    .Select(element => element.ElementId)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToArray()
            }))
            .ToArray();

        var unpackedGroups = plan.UnpackedElements
            .GroupBy(element => (element.Mark, SingleElementId: element.Mark is null ? element.ElementId : null))
            .Select(group => new UnpackedGroupResultViewModel(
                group.Key.Mark,
                group.Select(element => element.ElementId).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                group.First().Reason))
            .ToArray();

        return new OrderPackingPlanResultViewModel(plan.OrderId, pallets, unpackedGroups);
    }

    public static OrderPackingPlanResultViewModel Map(
        OrderPackingPlanResult result,
        IEnumerable<Element> orderElements)
    {
        var elementsById = orderElements.ToDictionary(element => element.Id, StringComparer.Ordinal);
        var unpackedGroups = result.UnpackedElements
            .GroupBy(failure => (failure.Mark, SingleElementId: failure.Mark is null ? failure.ElementId : null))
            .Select(group =>
            {
                var ids = group.Select(failure => failure.ElementId).ToArray();
                return new UnpackedGroupResultViewModel(
                    group.Key.Mark,
                    ids,
                    DescribeFailure(group.First().Kind, ids.Select(id => elementsById[id]).ToArray()));
            })
            .ToArray();

        return new OrderPackingPlanResultViewModel(
            result.OrderId,
            result.Pallets.Select(MapPallet).ToArray(),
            unpackedGroups);
    }

    private static PackedPalletResultViewModel MapPallet(PackedPalletPlan pallet)
    {
        if (pallet.RequiresManualPlacement)
        {
            return new PackedPalletResultViewModel(
                pallet.SequenceNumber,
                pallet.PalletDefinitionName,
                "Placering udføres manuelt",
                "Placér elementerne på pallen efter manuel vurdering.",
                pallet.TotalHeightMm,
                pallet.TotalWeightKg,
                Array.Empty<PackedColumnResultViewModel>(),
                true,
                pallet.ManualElementIds);
        }

        var alongLength = pallet.Direction == PalletPlacementDirection.AlongLength;
        var columns = new List<PackedColumnResultViewModel>();
        PackedElementPlacement? previousBase = null;

        foreach (var placements in pallet.Elements.GroupBy(element => element.ColumnIndex).OrderBy(group => group.Key))
        {
            var layers = placements.OrderBy(element => element.Ymm).ToArray();
            var baseElement = layers[0];
            int? gapMm = null;
            if (previousBase is not null)
            {
                gapMm = alongLength
                    ? baseElement.Zmm - previousBase.Zmm - previousBase.WidthMm
                    : baseElement.Xmm - previousBase.Xmm - previousBase.LengthMm;
            }

            columns.Add(new PackedColumnResultViewModel(
                columns.Count + 1,
                gapMm,
                layers.Select((element, index) => MapElement(element, index == 0 ? null : layers[index - 1])).ToArray()));
            previousBase = baseElement;
        }

        return new PackedPalletResultViewModel(
            pallet.SequenceNumber,
            pallet.PalletDefinitionName,
            alongLength ? "Langs længden" : "Langs bredden",
            alongLength
                ? "Se søjlerne fra referencekortsiden. De er vist fra venstre mod højre."
                : "Se søjlerne fra højre langside, set fra referencekortsiden. De er vist fra venstre mod højre.",
            pallet.TotalHeightMm,
            pallet.TotalWeightKg,
            columns,
            false,
            Array.Empty<string>());
    }

    private static PackedElementResultViewModel MapElement(
        PackedElementPlacement element,
        PackedElementPlacement? below)
    {
        var orientation = (element.IsLaidDown, element.IsTurned) switch
        {
            (true, true) => "Vendt 90° i egen flade og lagt fladt",
            (true, false) => "Lagt fladt med den store flade mod pallen",
            (false, true) => "Vendt 90° i egen flade",
            _ => "Stående uden vending"
        };
        var instruction = below is null
            ? $"Placér direkte på pallen {DescribeEdgeOffset(element.Xmm, "referencekortsiden")} og {DescribeEdgeOffset(element.Zmm, "venstre langside")}."
            : $"Placér oven på {below.ElementId}. {DescribeStackOffset(element, below)}";

        return new PackedElementResultViewModel(
            element.ElementId, orientation, instruction,
            element.Xmm, element.Ymm, element.Zmm, element.LengthMm, element.HeightMm, element.WidthMm);
    }

    private static string DescribeEdgeOffset(int offsetMm, string edge) => offsetMm switch
    {
        0 => $"ved {edge}",
        < 0 => $"{Math.Abs(offsetMm)} mm uden for {edge}",
        _ => $"{offsetMm} mm fra {edge}"
    };

    private static string DescribeStackOffset(PackedElementPlacement element, PackedElementPlacement below)
    {
        var lengthOffset = element.Xmm - below.Xmm;
        var widthOffset = element.Zmm - below.Zmm;
        if (lengthOffset == 0 && widthOffset == 0)
        {
            return "Behold samme afstand til begge referencekanter som for elementet under.";
        }

        var offsets = new List<string>(2);
        if (lengthOffset != 0)
        {
            offsets.Add($"{Math.Abs(lengthOffset)} mm {(lengthOffset > 0 ? "væk fra" : "mod")} referencekortsiden");
        }
        if (widthOffset != 0)
        {
            offsets.Add($"{Math.Abs(widthOffset)} mm {(widthOffset > 0 ? "væk fra" : "mod")} venstre langside");
        }

        var unchangedEdge = lengthOffset == 0 ? "referencekortsiden" : "venstre langside";
        var unchanged = offsets.Count == 1 ? $" Behold samme afstand til {unchangedEdge}." : "";
        return $"Forskyd {string.Join(" og ", offsets)} i forhold til elementet under.{unchanged}";
    }

    private static string DescribeFailure(PackingFailureKind kind, IReadOnlyList<Element> elements)
    {
        switch (kind)
        {
            case PackingFailureKind.NoCompatiblePallet:
                var commonTypes = elements[0].AllowedPalletTypes
                    .Where(type => elements.All(element => element.AllowedPalletTypes.Any(allowed => allowed.Code == type.Code)))
                    .OrderBy(type => type.Code, StringComparer.Ordinal)
                    .Select(type => type.Code switch
                    {
                        PalletTypeCatalog.StandardWood => "standard træpalle",
                        PalletTypeCatalog.StandardSteel => "standard stålpalle",
                        PalletTypeCatalog.AFrame => "A-formet palle",
                        _ => type.DisplayName
                    })
                    .ToArray();

                if (commonTypes.Length == 0)
                {
                    return elements.Count == 1
                        ? "Elementet har ingen tilladte palletyper."
                        : "Elementerne med dette mærke har ingen fælles tilladt palletype.";
                }

                return $"Der findes ingen aktiv, ikke arkiveret palledefinition blandt de tilladte typer ({string.Join(", ", commonTypes)}).";

            case PackingFailureKind.ElementLimit:
                var constrained = elements.First(element => element.MaxOtherElementsOnPallet < elements.Count - 1);
                return constrained.MaxOtherElementsOnPallet < 0
                    ? $"{constrained.Id} har en ugyldig grænse for antal andre elementer på pallen."
                    : $"{constrained.Id} må højst dele palle med {constrained.MaxOtherElementsOnPallet} andre elementer. Mærket kræver {elements.Count - 1}.";

            case PackingFailureKind.Stacking:
                return "Ingen af de afprøvede søjleopstillinger overholder de aktuelle regler for stabling og orientering.";

            default:
                var obstacle = kind switch
                {
                    PackingFailureKind.PalletLength => "pallen overskrider den maksimale pallelængde",
                    PackingFailureKind.ColumnLength => "en søjle rækker ud over pallens tilladte mål",
                    PackingFailureKind.ColumnWidth => "en søjle er bredere end den tilgængelige plads på tværs af pallen",
                    PackingFailureKind.ColumnRowWidth => "søjlerne fylder for meget til at stå ved siden af hinanden, selv uden mellemrum",
                    PackingFailureKind.ColumnSpacing => "søjlerne kan stå ved siden af hinanden, men der er ikke plads til den valgte minimumsafstand",
                    PackingFailureKind.PalletHeight => "pakningen overskrider den maksimale pallehøjde",
                    PackingFailureKind.PalletWeight => "pakningen overskrider den maksimale pallevægt",
                    PackingFailureKind.HeightWidthRatio => "pakningen er for høj i forhold til pallens bredde",
                    _ => null
                };
                return obstacle is null
                    ? "Algoritmen fandt ingen placering inden for pallens mål og de aktuelle indstillinger."
                    : $"Algoritmen fandt ingen placering, der overholder alle grænser. En afprøvet placering faldt fra, fordi {obstacle}.";
        }
    }
}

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
                PalletLengthMm = pallet.PalletLengthMm,
                PalletWidthMm = pallet.PalletWidthMm,
                PalletDeckHeightMm = pallet.PalletHeightMm,
                RequiresManualPlacement = pallet.RequiresManualPlacement,
                ManualElementIds = pallet.Elements
                    .Where(element => element.PlacementStatusCode == "Manual")
                    .Select(element => element.ElementId)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToArray()
            }))
            .ToArray();

        var unpackedGroups = plan.UnpackedElements
            .Select(element => new
            {
                element.ElementId,
                element.Mark,
                Kind = Enum.TryParse<PackingFailureKind>(element.FailureKindCode, out var kind)
                    ? kind
                    : PackingFailureKind.Layout,
                Reason = SummarizeStoredReason(element.Reason)
            })
            .GroupBy(element => (element.Kind, element.Reason))
            .OrderBy(group => group.Key.Kind)
            .Select(group => new UnpackedGroupResultViewModel(
                group.Key.Kind,
                DescribeFailureTitle(group.Key.Kind),
                group.Key.Reason,
                group.OrderBy(element => element.ElementId, StringComparer.Ordinal)
                    .Select(element => new UnpackedElementResultViewModel(
                        element.ElementId,
                        element.Mark))
                    .ToArray()))
            .ToArray();

        return new OrderPackingPlanResultViewModel(plan.OrderId, pallets, unpackedGroups);
    }

    public static OrderPackingPlanResultViewModel Map(
        OrderPackingPlanResult result,
        IEnumerable<Element> orderElements)
    {
        var elementsById = orderElements.ToDictionary(element => element.Id, StringComparer.Ordinal);
        var unpackedGroups = result.UnpackedElements
            .Select(failure =>
            {
                var reason = failure.Blockers.Count > 0
                    ? SummarizeBlockers(failure.Blockers)
                    : DescribeFailure(failure.Kind, [elementsById[failure.ElementId]]);
                return (Failure: failure, Reason: reason);
            })
            .GroupBy(item => (item.Failure.Kind, item.Reason))
            .OrderBy(group => group.Key.Kind)
            .Select(group => new UnpackedGroupResultViewModel(
                group.Key.Kind,
                DescribeFailureTitle(group.Key.Kind),
                group.Key.Reason,
                group.OrderBy(item => item.Failure.ElementId, StringComparer.Ordinal)
                    .Select(item => new UnpackedElementResultViewModel(
                        item.Failure.ElementId,
                        item.Failure.Mark))
                    .ToArray()))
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
            var palletTypeName = pallet.PalletTypeCode switch
            {
                PalletTypeCatalog.AFrame => "A-formet palle",
                PalletTypeCatalog.StandardWood => "standard træpalle",
                PalletTypeCatalog.StandardSteel => "standard stålpalle",
                _ => pallet.PalletDefinitionName
            };

            return new PackedPalletResultViewModel(
                pallet.SequenceNumber,
                palletTypeName,
                pallet.PalletLengthMm,
                pallet.PalletWidthMm,
                pallet.PalletDeckHeightMm,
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
            pallet.PalletLengthMm,
            pallet.PalletWidthMm,
            pallet.PalletDeckHeightMm,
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
                var allowedTypeNames = elements
                    .SelectMany(element => element.AllowedPalletTypes)
                    .DistinctBy(type => type.Code, StringComparer.Ordinal)
                    .OrderBy(type => type.Code, StringComparer.Ordinal)
                    .Select(type => type.Code switch
                    {
                        PalletTypeCatalog.StandardWood => "standard træpalle",
                        PalletTypeCatalog.StandardSteel => "standard stålpalle",
                        PalletTypeCatalog.AFrame => "A-formet palle",
                        _ => type.DisplayName
                    })
                    .ToArray();

                if (allowedTypeNames.Length == 0)
                {
                    return elements.Count == 1
                        ? "Elementet har ingen tilladte palletyper."
                        : "Elementerne har ingen tilladte palletyper.";
                }

                return elements.Count == 1
                    ? $"Der findes ingen aktiv, ikke arkiveret palledefinition af den tilladte type ({string.Join(", ", allowedTypeNames)})."
                    : $"Der findes ingen aktiv, ikke arkiveret palledefinition blandt elementernes tilladte typer ({string.Join(", ", allowedTypeNames)}).";

            case PackingFailureKind.ElementLimit:
                var constrained = elements.First(element => element.MaxOtherElementsOnPallet < 0);
                return constrained.MaxOtherElementsOnPallet < 0
                    ? $"{constrained.Id} har en ugyldig grænse for antal andre elementer på pallen."
                    : "Elementets grænse for antal andre elementer på pallen er overskredet.";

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

    private static string SummarizeBlockers(IReadOnlyList<PackingFailureDetail> blockers)
    {
        var reasons = blockers
            .GroupBy(blocker => blocker.Kind)
            .OrderBy(group => group.Key)
            .Select(group => LowercaseFirstLetter(group.First().Message))
            .Distinct(StringComparer.Ordinal)
            .Take(2)
            .ToArray();

        return $"Ingen af de relevante palledefinitioner passer til elementet, fordi {string.Join(" Derudover: ", reasons)}";
    }

    private static string LowercaseFirstLetter(string value) =>
        value.Length == 0 ? value : char.ToLowerInvariant(value[0]) + value[1..];

    private static string SummarizeStoredReason(string reason)
    {
        var firstReason = reason
        .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Contains(": ", StringComparison.Ordinal)
                ? line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..]
                : line)
            .FirstOrDefault();

        return string.IsNullOrWhiteSpace(firstReason)
            ? "Ingen passende palledefinition blev fundet."
            : $"Ingen af de relevante palledefinitioner passer til elementet, fordi {firstReason}";
    }

    private static string DescribeFailureTitle(PackingFailureKind kind) => kind switch
    {
        PackingFailureKind.NoCompatiblePallet => "Ingen tilgængelig palledefinition",
        PackingFailureKind.ElementLimit => "Elementernes pallebegrænsninger",
        PackingFailureKind.PalletLength => "Maksimal pallelængde",
        PackingFailureKind.ColumnLength => "Søjlen er for lang til pallen",
        PackingFailureKind.ColumnWidth => "Søjlen er for bred til pallen",
        PackingFailureKind.ColumnRowWidth => "Søjlerne fylder for meget på tværs",
        PackingFailureKind.ColumnSpacing => "Minimumsafstand kan ikke overholdes",
        PackingFailureKind.PalletHeight => "Maksimal pallehøjde",
        PackingFailureKind.PalletWeight => "Maksimal pallevægt",
        PackingFailureKind.HeightWidthRatio => "Maksimal højde/bredde faktor",
        PackingFailureKind.Stacking => "Stabling eller orientering",
        PackingFailureKind.MaxLayers => "Maksimalt antal lag",
        PackingFailureKind.StackedElementWeight => "Maksimal vægt for stablet element",
        PackingFailureKind.StackedHeight => "Maksimal stablehøjde",
        PackingFailureKind.StackedElementOverhang => "Overmål mellem stablede elementer",
        PackingFailureKind.WeightOnSupportedElement => "Vægt oven på et element",
        _ => "Ingen gyldig placering fundet"
    };
}

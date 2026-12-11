using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// Generates a deterministic first-draft plan for one order. It prefers adding marked
/// elements to loads containing the same mark, respects pallet eligibility and item-count
/// rules, and only retains additions for which at least one complete column layout fits.
/// </summary>
public sealed class OrderPackingPlanGenerator
{
    private readonly PalletColumnCandidatePlanner _columnCandidatePlanner;
    private readonly PalletLayoutCandidatePlanner _layoutCandidatePlanner;

    public OrderPackingPlanGenerator(
        PalletColumnCandidatePlanner? columnCandidatePlanner = null,
        PalletLayoutCandidatePlanner? layoutCandidatePlanner = null)
    {
        _columnCandidatePlanner = columnCandidatePlanner ?? new PalletColumnCandidatePlanner();
        _layoutCandidatePlanner = layoutCandidatePlanner ?? new PalletLayoutCandidatePlanner();
    }

    public OrderPackingPlanResult Generate(
        Order order,
        IEnumerable<PalletDefinition> palletDefinitions,
        PalletOptimizationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(palletDefinitions);
        ArgumentNullException.ThrowIfNull(settings);

        var definitions = palletDefinitions.ToArray();
        var preparation = OrderPackingPreprocessor.Prepare(order, definitions);
        var unpacked = preparation.UnplaceableUnits
            .SelectMany(unit => DescribeFailure(
                unit,
                string.Join(" ", unit.Issues),
                unit.EligiblePalletDefinitions.Count == 0
                    ? PackingFailureKind.NoCompatiblePallet
                    : PackingFailureKind.ElementLimit))
            .ToList();
        var units = preparation.Units
            .Where(unit => unit.IsPlaceable)
            .OrderBy(unit => unit.EligiblePalletDefinitions.Count)
            .ThenByDescending(unit => unit.Elements.Count)
            // Place items with the tightest per-pallet item-count limit first. This gives
            // similarly marked, constrained items a chance to share a pallet before more
            // flexible items consume their remaining capacity.
            .ThenBy(unit => unit.Elements.Min(element => element.MaxOtherElementsOnPallet))
            .ThenBy(unit => unit.Group.Mark is null ? 0 : 1)
            .ThenBy(unit => unit.Group.Mark, StringComparer.Ordinal)
            .ThenBy(unit => unit.Elements[0].Id, StringComparer.Ordinal)
            .ToArray();

        var packedLoads = new List<PackedPalletPlanCandidate>();
        var manualRecommendations = new List<ManualPalletCandidate>();

        foreach (var unit in units)
        {
            if (!unit.MustBeAlone)
            {
                var additions = packedLoads
                    .Select((load, index) => new
                    {
                        Index = index,
                        MarkAffinityRank = GetMarkAffinityRank(load.Load.Elements, unit.Group.Mark),
                        Attempt = TryCreateCandidate(load.Load.Units.Append(unit).ToArray(), load.Load.PalletDefinition, settings)
                    })
                    .Where(attempt => attempt.Attempt.Candidate is not null)
                    .OrderBy(attempt => attempt.MarkAffinityRank)
                    .ThenBy(attempt => attempt.Attempt.Candidate!.Layout.Load.PalletDefinition.SelectionWeight)
                    .ThenByDescending(attempt => attempt.Attempt.Candidate!.Layout.Load.Elements.Count)
                    .ThenBy(attempt => GetCandidateScore(attempt.Attempt.Candidate!.Layout), CandidateScoreComparer.Instance)
                    .ToArray();

                if (additions.Length > 0)
                {
                    var best = additions[0];
                    packedLoads[best.Index] = best.Attempt.Candidate!;
                    continue;
                }
            }

            var automaticDefinitions = unit.EligiblePalletDefinitions
                .Where(definition => definition.PalletTypeCode != PalletTypeCatalog.AFrame)
                .ToArray();
            var attempts = automaticDefinitions
                .OrderBy(definition => definition.SelectionWeight)
                .ThenBy(definition => definition.Id)
                .Select(definition => TryCreateCandidate([unit], definition, settings))
                .ToArray();
            var newLoad = attempts
                .Where(attempt => attempt.Candidate is not null)
                .OrderBy(attempt => attempt.Candidate!.Layout.ColumnCandidate.HasLaidDownElement)
                .ThenBy(attempt => attempt.Candidate!.Layout.Load.PalletDefinition.SelectionWeight)
                .ThenBy(attempt => GetCandidateScore(attempt.Candidate!.Layout), CandidateScoreComparer.Instance)
                .Select(attempt => attempt.Candidate)
                .FirstOrDefault();

            if (newLoad is null)
            {
                var manualCandidate = TryAddToManualRecommendation(unit, manualRecommendations);
                if (manualCandidate is not null)
                {
                    if (manualCandidate.IsNew)
                    {
                        manualRecommendations.Add(manualCandidate.Candidate);
                    }
                    else
                    {
                        manualRecommendations[manualCandidate.Index] = manualCandidate.Candidate;
                    }

                    continue;
                }

                var failureBlockers = attempts
                    .SelectMany(attempt => attempt.Blockers)
                    .GroupBy(blocker => (blocker.Kind, blocker.PalletDefinitionName))
                    .Select(group => group.First())
                    .ToArray();
                var primaryFailureKind = failureBlockers
                    .GroupBy(blocker => blocker.Kind)
                    .OrderByDescending(group => group.Count())
                    .ThenBy(group => group.Key)
                    .Select(group => (PackingFailureKind?)group.Key)
                    .FirstOrDefault();
                var failure = attempts.FirstOrDefault(attempt => !string.IsNullOrWhiteSpace(attempt.Reason));
                unpacked.AddRange(DescribeFailure(
                    unit,
                    failure?.Reason ?? "Ingen lovlig søjleopstilling kunne laves med de aktuelle regler for stabling og orientering.",
                    primaryFailureKind ?? failure?.FailureKind ?? PackingFailureKind.Stacking,
                    failureBlockers));
                continue;
            }

            packedLoads.Add(newLoad);
        }

        var pallets = packedLoads
            .Select((candidate, index) => ToPackedPalletPlan(index + 1, candidate.Layout))
            .Concat(manualRecommendations.Select((candidate, index) => ToManualPalletPlan(
                packedLoads.Count + index + 1,
                candidate)))
            .ToArray();

        return new OrderPackingPlanResult(order.Id, pallets, unpacked);
    }

    private static ManualPalletAddition? TryAddToManualRecommendation(
        PalletPackingUnit unit,
        IReadOnlyList<ManualPalletCandidate> manualRecommendations)
    {
        var definitions = unit.EligiblePalletDefinitions
            .Where(definition => definition.PalletTypeCode == PalletTypeCatalog.AFrame)
            .OrderBy(definition => definition.SelectionWeight)
            .ThenBy(definition => definition.Id)
            .ToArray();

        foreach (var existing in manualRecommendations.Select((candidate, index) => (candidate, index)))
        {
            var definition = definitions.FirstOrDefault(candidate =>
                candidate.PalletTypeCode == existing.candidate.Definition.PalletTypeCode);
            if (definition is not null)
            {
                // This list recommends a pallet type for manual handling. It is not a
                // claim that these elements fit together on one physical pallet.
                var combinedUnits = existing.candidate.Units.Append(unit).ToArray();
                return new ManualPalletAddition(
                    new ManualPalletCandidate(existing.candidate.Definition, combinedUnits),
                    existing.index,
                    false);
            }
        }

        foreach (var definition in definitions)
        {
            return new ManualPalletAddition(
                new ManualPalletCandidate(definition, [unit]),
                -1,
                true);
        }

        return null;
    }

    /// <summary>
    /// Prefers matching marks, then unmarked loads, before loads carrying other marks.
    /// This is a deterministic affinity preference, not a hard compatibility rule.
    /// </summary>
    private static int GetMarkAffinityRank(IEnumerable<Element> existingElements, string? incomingMark)
    {
        var existingMarks = existingElements
            .Select(element => NormalizeMark(element.Mark))
            .Where(mark => mark is not null)
            .ToHashSet(StringComparer.Ordinal);
        var normalizedIncomingMark = NormalizeMark(incomingMark);

        if (normalizedIncomingMark is null)
        {
            return existingMarks.Count == 0 ? 0 : 1;
        }

        if (existingMarks.Contains(normalizedIncomingMark))
        {
            return 0;
        }

        return existingMarks.Count == 0 ? 1 : 2;
    }

    private static string? NormalizeMark(string? mark) =>
        string.IsNullOrWhiteSpace(mark) ? null : mark.Trim();

    private static PackedPalletPlan ToManualPalletPlan(int sequenceNumber, ManualPalletCandidate candidate)
    {
        var elements = candidate.Units.SelectMany(unit => unit.Elements)
            .OrderBy(element => element.Id, StringComparer.Ordinal)
            .ToArray();
        return new PackedPalletPlan(
            sequenceNumber,
            candidate.Definition.Id,
            candidate.Definition.Name,
            candidate.Definition.PalletTypeCode,
            PalletPlacementDirection.AlongLength,
            candidate.Definition.HeightMm,
            candidate.Definition.OwnWeightKg + elements.Sum(element => element.WeightKg),
            Array.Empty<PackedElementPlacement>())
        {
            PalletLengthMm = candidate.Definition.LengthMm,
            PalletWidthMm = candidate.Definition.WidthMm,
            PalletDeckHeightMm = candidate.Definition.HeightMm,
            RequiresManualPlacement = true,
            ManualElementIds = elements.Select(element => element.Id).ToArray()
        };
    }

    private static IEnumerable<UnpackedElementFailure> DescribeFailure(
        PalletPackingUnit unit,
        string reason,
        PackingFailureKind kind,
        IReadOnlyList<PackingFailureDetail>? blockers = null) =>
        unit.Elements.Select(element => new UnpackedElementFailure(element.Id, reason)
        {
            Mark = unit.Group.Mark,
            Kind = kind,
            Blockers = blockers ?? Array.Empty<PackingFailureDetail>()
        });

    private CandidateAttempt TryCreateCandidate(
        IReadOnlyList<PalletPackingUnit> units,
        PalletDefinition definition,
        PalletOptimizationSettings settings)
    {
        var loadResult = PalletLoadCandidateBuilder.TryCreate(units, definition);
        if (loadResult.Candidate is null)
        {
            return CandidateAttempt.Failure(
                loadResult.Reason!,
                PackingFailureKind.Layout,
                [new PackingFailureDetail(PackingFailureKind.Layout, loadResult.Reason!, definition.Name)]);
        }

        var rejectedPlacements = new List<PackingFailureDetail>();
        var columnCandidates = Enum.GetValues<PalletPlacementDirection>()
            .SelectMany(direction => _columnCandidatePlanner
                .CreateCandidates(loadResult.Candidate, direction, settings, rejectedPlacements: rejectedPlacements)
                .Select(columns => (Direction: direction, Columns: columns)))
            .ToArray();

        var layoutFailures = new List<PackingFailureDetail>();
        foreach (var orientationGroup in columnCandidates
                     .GroupBy(candidate => candidate.Columns.HasLaidDownElement)
                     .OrderBy(group => group.Key))
        {
            var layouts = new List<PalletLayoutCandidate>();
            foreach (var candidate in orientationGroup)
            {
                var result = _layoutCandidatePlanner.TryCreate(
                    loadResult.Candidate,
                    candidate.Direction,
                    candidate.Columns,
                    settings);
                if (result.Candidate is not null)
                {
                    layouts.Add(result.Candidate);
                }
                else if (result.Failures.Count > 0)
                {
                    layoutFailures.AddRange(result.Failures.Select(failure =>
                        failure with { PalletDefinitionName = definition.Name }));
                }
            }

            var bestLayout = layouts.OrderBy(GetCandidateScore, CandidateScoreComparer.Instance).FirstOrDefault();
            if (bestLayout is not null)
            {
                return CandidateAttempt.Success(new PackedPalletPlanCandidate(loadResult.Candidate, bestLayout));
            }
        }

        if (layoutFailures.Count > 0)
        {
            var distinctFailures = layoutFailures
                .GroupBy(failure => (failure.Kind, failure.PalletDefinitionName))
                .Select(group => group.First())
                .ToArray();
            return CandidateAttempt.Failure(
                distinctFailures[0].Message,
                distinctFailures[0].Kind,
                distinctFailures);
        }

        return columnCandidates.Length == 0
            ? CandidateAttempt.Failure(
                DescribeNoColumnArrangement(loadResult.Candidate, settings, rejectedPlacements),
                rejectedPlacements.FirstOrDefault()?.Kind ?? PackingFailureKind.Stacking,
                (rejectedPlacements.Count == 0
                    ? [new PackingFailureDetail(
                        PackingFailureKind.Stacking,
                        DescribeNoColumnArrangement(loadResult.Candidate, settings, rejectedPlacements))]
                    : rejectedPlacements)
                    .Select(failure => failure with { PalletDefinitionName = definition.Name })
                    .ToArray())
            : CandidateAttempt.Failure(
                "Ingen søjleopstilling kunne overholde pallens mål og indstillinger.",
                PackingFailureKind.Layout,
                [new PackingFailureDetail(PackingFailureKind.Layout,
                    "Ingen søjleopstilling kunne overholde pallens mål og indstillinger.", definition.Name)]);
    }

    private static string DescribeNoColumnArrangement(
        PalletLoadCandidate load,
        PalletOptimizationSettings settings,
        IReadOnlyList<PackingFailureDetail> rejectedPlacements)
    {
        if (rejectedPlacements.Count > 0)
        {
            return rejectedPlacements[0].Message;
        }

        var activeConstraints = new List<string>();
        if (settings.MaxLayers is int maxLayers) activeConstraints.Add($"maks. {maxLayers} lag");
        if (settings.MaxStackedElementWeightKg is decimal maxWeight) activeConstraints.Add($"maks. {maxWeight:0.##} kg for et stablet element");
        if (settings.MaxStackWeightPercentOfElementOwnWeight is decimal maxPercent) activeConstraints.Add($"maks. {maxPercent:0.##}% vægt oven på hvert element");
        if (settings.MaxTotalStackedElementOverhangPercent is decimal maxOverhang) activeConstraints.Add($"maks. {maxOverhang:0.##}% samlet overmål mellem stablede elementer");

        return activeConstraints.Count == 0
            ? "Ingen lovlig søjleopstilling kunne laves med de aktuelle regler for stabling og orientering."
            : $"Ingen lovlig søjleopstilling kunne laves. Algoritmen afprøvede indstillingerne: {string.Join(", ", activeConstraints)}.";
    }

    private static CandidateScore GetCandidateScore(PalletLayoutCandidate layout)
    {
        var target = Math.Min(5, layout.Load.Elements.Count);
        return new CandidateScore(
            Math.Abs(layout.ColumnCandidate.TargetColumnCount - target),
            layout.ColumnCandidate.ColumnHeightRangeMm,
            layout.ColumnCandidate.MaximumColumnHeightMm,
            layout.Direction == PalletPlacementDirection.AlongLength ? 0 : 1);
    }

    private static PackedPalletPlan ToPackedPalletPlan(int sequenceNumber, PalletLayoutCandidate layout)
    {
        var placements = new List<PackedElementPlacement>(layout.Load.Elements.Count);
        var palletHeightMm = layout.Load.PalletDefinition.HeightMm;

        foreach (var columnPlacement in layout.Placements)
        {
            var heightFromPalletMm = palletHeightMm;
            foreach (var oriented in columnPlacement.Column.Elements)
            {
                var (elementLengthMm, elementWidthMm) = oriented.GetPalletAxisDimensions(layout.Direction);

                placements.Add(new PackedElementPlacement(
                    oriented.Element.Id,
                    columnPlacement.Xmm + (columnPlacement.FootprintLengthMm - elementLengthMm) / 2,
                    heightFromPalletMm,
                    columnPlacement.Zmm + (columnPlacement.FootprintWidthMm - elementWidthMm) / 2,
                    layout.Direction.ToString(),
                    oriented.IsTurned,
                    oriented.IsLaidDown)
                {
                    ColumnIndex = columnPlacement.ColumnIndex,
                    LengthMm = elementLengthMm,
                    HeightMm = oriented.HeightMm,
                    WidthMm = elementWidthMm
                });

                heightFromPalletMm += oriented.HeightMm;
            }
        }

        return new PackedPalletPlan(
            sequenceNumber,
            layout.Load.PalletDefinition.Id,
            layout.Load.PalletDefinition.Name,
            layout.Load.PalletDefinition.PalletTypeCode,
            layout.Direction,
            layout.TotalHeightMm,
            layout.TotalWeightKg,
            placements.OrderBy(placement => placement.ElementId, StringComparer.Ordinal).ToArray())
        {
            PalletLengthMm = layout.Load.PalletDefinition.LengthMm,
            PalletWidthMm = layout.Load.PalletDefinition.WidthMm,
            PalletDeckHeightMm = palletHeightMm
        };
    }

    private sealed record PackedPalletPlanCandidate(PalletLoadCandidate Load, PalletLayoutCandidate Layout);
    private sealed record ManualPalletCandidate(PalletDefinition Definition, IReadOnlyList<PalletPackingUnit> Units);
    private sealed record ManualPalletAddition(ManualPalletCandidate Candidate, int Index, bool IsNew);

    private sealed record CandidateAttempt(
        PackedPalletPlanCandidate? Candidate,
        string? Reason,
        PackingFailureKind FailureKind,
        IReadOnlyList<PackingFailureDetail> Blockers)
    {
        public static CandidateAttempt Success(PackedPalletPlanCandidate candidate) =>
            new(candidate, null, PackingFailureKind.Layout, Array.Empty<PackingFailureDetail>());

        public static CandidateAttempt Failure(
            string reason,
            PackingFailureKind kind = PackingFailureKind.Layout,
            IReadOnlyList<PackingFailureDetail>? blockers = null) =>
            new(null, reason, kind, blockers ?? [new PackingFailureDetail(kind, reason)]);
    }

    private readonly record struct CandidateScore(
        int ColumnCountDistance,
        int ColumnHeightRangeMm,
        int MaximumColumnHeightMm,
        int DirectionOrder);

    private sealed class CandidateScoreComparer : IComparer<CandidateScore>
    {
        public static CandidateScoreComparer Instance { get; } = new();

        public int Compare(CandidateScore x, CandidateScore y)
        {
            var comparison = x.ColumnCountDistance.CompareTo(y.ColumnCountDistance);
            if (comparison != 0) return comparison;
            comparison = x.ColumnHeightRangeMm.CompareTo(y.ColumnHeightRangeMm);
            if (comparison != 0) return comparison;
            comparison = x.MaximumColumnHeightMm.CompareTo(y.MaximumColumnHeightMm);
            return comparison != 0 ? comparison : x.DirectionOrder.CompareTo(y.DirectionOrder);
        }
    }
}

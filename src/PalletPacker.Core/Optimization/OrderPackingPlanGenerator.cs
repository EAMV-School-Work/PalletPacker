using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// Generates a deterministic first-draft plan for one order. It keeps marked groups
/// together, respects pallet eligibility and item-count rules, and only retains pallet
/// additions for which at least one complete column layout fits.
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
            .ThenBy(unit => unit.Group.Mark is null ? 0 : 1)
            .ThenBy(unit => unit.Group.Mark, StringComparer.Ordinal)
            .ThenBy(unit => unit.Elements[0].Id, StringComparer.Ordinal)
            .ToArray();

        var packedLoads = new List<PackedPalletPlanCandidate>();
        var manualPallets = new List<ManualPalletCandidate>();

        foreach (var unit in units)
        {
            if (!unit.MustBeAlone)
            {
                var additions = packedLoads
                    .Select((load, index) => new
                    {
                        Index = index,
                        Attempt = TryCreateCandidate(load.Load.Units.Append(unit).ToArray(), load.Load.PalletDefinition, settings)
                    })
                    .Where(attempt => attempt.Attempt.Candidate is not null)
                    .OrderByDescending(attempt => attempt.Attempt.Candidate!.Layout.Load.PalletDefinition.SelectionWeight)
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
                .OrderByDescending(definition => definition.SelectionWeight)
                .ThenBy(definition => definition.Id)
                .Select(definition => TryCreateCandidate([unit], definition, settings))
                .ToArray();
            var newLoad = attempts
                .Where(attempt => attempt.Candidate is not null)
                .OrderBy(attempt => attempt.Candidate!.Layout.ColumnCandidate.HasLaidDownElement)
                .ThenByDescending(attempt => attempt.Candidate!.Layout.Load.PalletDefinition.SelectionWeight)
                .ThenBy(attempt => GetCandidateScore(attempt.Candidate!.Layout), CandidateScoreComparer.Instance)
                .Select(attempt => attempt.Candidate)
                .FirstOrDefault();

            if (newLoad is null)
            {
                var manualCandidate = TryAddToManualPallet(unit, manualPallets, settings);
                if (manualCandidate is not null)
                {
                    if (manualCandidate.IsNew)
                    {
                        manualPallets.Add(manualCandidate.Candidate);
                    }
                    else
                    {
                        manualPallets[manualCandidate.Index] = manualCandidate.Candidate;
                    }

                    continue;
                }

                var failure = attempts.FirstOrDefault(attempt => !string.IsNullOrWhiteSpace(attempt.Reason));
                unpacked.AddRange(DescribeFailure(
                    unit,
                    failure?.Reason ?? "No legal column arrangement could be made under the current stacking settings.",
                    failure?.FailureKind ?? PackingFailureKind.Stacking));
                continue;
            }

            packedLoads.Add(newLoad);
        }

        var pallets = packedLoads
            .Select((candidate, index) => ToPackedPalletPlan(index + 1, candidate.Layout))
            .Concat(manualPallets.Select((candidate, index) => ToManualPalletPlan(
                packedLoads.Count + index + 1,
                candidate)))
            .ToArray();

        return new OrderPackingPlanResult(order.Id, pallets, unpacked);
    }

    private static ManualPalletAddition? TryAddToManualPallet(
        PalletPackingUnit unit,
        IReadOnlyList<ManualPalletCandidate> manualPallets,
        PalletOptimizationSettings settings)
    {
        var definitions = unit.EligiblePalletDefinitions
            .Where(definition => definition.PalletTypeCode == PalletTypeCatalog.AFrame)
            .OrderByDescending(definition => definition.SelectionWeight)
            .ThenBy(definition => definition.Id)
            .ToArray();

        foreach (var definition in definitions)
        {
            if (!unit.MustBeAlone)
            {
                for (var index = 0; index < manualPallets.Count; index++)
                {
                    var existing = manualPallets[index];
                    if (existing.Definition.Id != definition.Id)
                    {
                        continue;
                    }

                    var combinedUnits = existing.Units.Append(unit).ToArray();
                    if (CanSuggestManualPallet(combinedUnits, definition, settings))
                    {
                        return new ManualPalletAddition(
                            new ManualPalletCandidate(definition, combinedUnits),
                            index,
                            false);
                    }
                }
            }

            if (CanSuggestManualPallet([unit], definition, settings))
            {
                return new ManualPalletAddition(
                    new ManualPalletCandidate(definition, [unit]),
                    -1,
                    true);
            }
        }

        return null;
    }

    private static bool CanSuggestManualPallet(
        IReadOnlyList<PalletPackingUnit> units,
        PalletDefinition definition,
        PalletOptimizationSettings settings)
    {
        if (!PalletLoadCandidateBuilder.TryCreate(units, definition).IsValid)
        {
            return false;
        }

        var totalWeightKg = definition.OwnWeightKg + units.Sum(unit => unit.Elements.Sum(element => element.WeightKg));
        var maxWeightKg = settings.MaxPackedPalletWeightKg is decimal configuredMax
            ? Math.Min(configuredMax, definition.MaxWeightKg)
            : definition.MaxWeightKg;
        return totalWeightKg <= maxWeightKg;
    }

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
            RequiresManualPlacement = true,
            ManualElementIds = elements.Select(element => element.Id).ToArray()
        };
    }

    private static IEnumerable<UnpackedElementFailure> DescribeFailure(
        PalletPackingUnit unit,
        string reason,
        PackingFailureKind kind) =>
        unit.Elements.Select(element => new UnpackedElementFailure(element.Id, reason)
        {
            Mark = unit.Group.Mark,
            Kind = kind
        });

    private CandidateAttempt TryCreateCandidate(
        IReadOnlyList<PalletPackingUnit> units,
        PalletDefinition definition,
        PalletOptimizationSettings settings)
    {
        var loadResult = PalletLoadCandidateBuilder.TryCreate(units, definition);
        if (loadResult.Candidate is null)
        {
            return CandidateAttempt.Failure(loadResult.Reason!);
        }

        var columnCandidates = Enum.GetValues<PalletPlacementDirection>()
            .SelectMany(direction => _columnCandidatePlanner
                .CreateCandidates(loadResult.Candidate, direction, settings)
                .Select(columns => (Direction: direction, Columns: columns)))
            .ToArray();

        PalletLayoutCandidateBuildResult? firstLayoutFailure = null;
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
                else if (!string.IsNullOrWhiteSpace(result.Reason))
                {
                    firstLayoutFailure ??= result;
                }
            }

            var bestLayout = layouts.OrderBy(GetCandidateScore, CandidateScoreComparer.Instance).FirstOrDefault();
            if (bestLayout is not null)
            {
                return CandidateAttempt.Success(new PackedPalletPlanCandidate(loadResult.Candidate, bestLayout));
            }
        }

        if (firstLayoutFailure is not null)
        {
            return CandidateAttempt.Failure(firstLayoutFailure.Reason!, firstLayoutFailure.FailureKind);
        }

        return columnCandidates.Length == 0
            ? CandidateAttempt.Failure(
                "No legal column arrangement could be made under the current stacking settings.",
                PackingFailureKind.Stacking)
            : CandidateAttempt.Failure("No column arrangement fits this pallet's dimensions and configured limits.");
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
            placements.OrderBy(placement => placement.ElementId, StringComparer.Ordinal).ToArray());
    }

    private sealed record PackedPalletPlanCandidate(PalletLoadCandidate Load, PalletLayoutCandidate Layout);
    private sealed record ManualPalletCandidate(PalletDefinition Definition, IReadOnlyList<PalletPackingUnit> Units);
    private sealed record ManualPalletAddition(ManualPalletCandidate Candidate, int Index, bool IsNew);

    private sealed record CandidateAttempt(
        PackedPalletPlanCandidate? Candidate,
        string? Reason,
        PackingFailureKind FailureKind)
    {
        public static CandidateAttempt Success(PackedPalletPlanCandidate candidate) =>
            new(candidate, null, PackingFailureKind.Layout);

        public static CandidateAttempt Failure(string reason, PackingFailureKind kind = PackingFailureKind.Layout) =>
            new(null, reason, kind);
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

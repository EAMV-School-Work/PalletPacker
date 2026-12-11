using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// Tries alternative column counts and returns candidates closest to the preferred count first.
/// Each candidate exposes column-height metrics so later pallet planning can compare them.
/// It does not yet test whether columns fit a pallet.
/// </summary>
public sealed class PalletColumnCandidatePlanner
{
    private readonly PalletColumnPlanner _columnPlanner;

    public PalletColumnCandidatePlanner(PalletColumnPlanner? columnPlanner = null)
    {
        _columnPlanner = columnPlanner ?? new PalletColumnPlanner();
    }

    public IReadOnlyList<PalletColumnCandidate> CreateCandidates(
        PalletLoadCandidate loadCandidate,
        PalletPlacementDirection direction,
        PalletOptimizationSettings settings,
        int preferredColumnCount = 5,
        ICollection<PackingFailureDetail>? rejectedPlacements = null)
    {
        ArgumentNullException.ThrowIfNull(loadCandidate);

        return CreateCandidatesCore(
            loadCandidate.Elements,
            direction,
            settings,
            preferredColumnCount,
            loadCandidate.PalletDefinition,
            rejectedPlacements);
    }

    public IReadOnlyList<PalletColumnCandidate> CreateCandidates(
        IReadOnlyList<Element> elements,
        PalletPlacementDirection direction,
        PalletOptimizationSettings settings,
        int preferredColumnCount = 5,
        ICollection<PackingFailureDetail>? rejectedPlacements = null)
    {
        return CreateCandidatesCore(elements, direction, settings, preferredColumnCount, null, rejectedPlacements);
    }

    private IReadOnlyList<PalletColumnCandidate> CreateCandidatesCore(
        IReadOnlyList<Element> elements,
        PalletPlacementDirection direction,
        PalletOptimizationSettings settings,
        int preferredColumnCount,
        PalletDefinition? pallet,
        ICollection<PackingFailureDetail>? rejectedPlacements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(settings);

        if (preferredColumnCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(preferredColumnCount));
        }

        if (elements.Count == 0)
        {
            return Array.Empty<PalletColumnCandidate>();
        }

        var targetCounts = Enumerable.Range(1, elements.Count)
            .OrderBy(count => Math.Abs(count - Math.Min(preferredColumnCount, elements.Count)))
            .ThenBy(count => count > preferredColumnCount)
            .ThenByDescending(count => count);

        var candidates = new List<PalletColumnCandidate>();
        foreach (var targetCount in targetCounts)
        {
            foreach (var columns in _columnPlanner.CreatePlans(
                    elements,
                    targetCount,
                    direction,
                    settings,
                    pallet is null ? null : pallet.MaxHeightMm - pallet.HeightMm,
                    pallet,
                    rejectedPlacements))
            {
                candidates.Add(new PalletColumnCandidate(targetCount, columns));
            }
        }

        return candidates
            .OrderBy(candidate => Math.Abs(
                candidate.TargetColumnCount - Math.Min(preferredColumnCount, elements.Count)))
            .ThenBy(candidate => candidate.TargetColumnCount > preferredColumnCount)
            .ThenBy(candidate => candidate.ColumnHeightRangeMm)
            .ThenBy(candidate => candidate.MaximumColumnHeightMm)
            .ThenByDescending(candidate => candidate.TargetColumnCount)
            .ToArray();
    }
}

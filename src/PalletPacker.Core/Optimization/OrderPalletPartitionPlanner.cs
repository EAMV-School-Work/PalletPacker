namespace PalletPacker.Core.Optimization;

/// <summary>
/// Assigns the order's indivisible packing units to provisional pallet loads while
/// respecting pallet-type and maximum-other-elements rules. It does not check geometry.
/// </summary>
public sealed class OrderPalletPartitionPlanner
{
    public OrderPalletPartition Plan(OrderPackingPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(preparation);

        var unplaceable = preparation.UnplaceableUnits
            .Select(unit => new PackingUnitFailure(unit, string.Join(" ", unit.Issues)))
            .ToList();
        var units = preparation.Units
            .Where(unit => unit.IsPlaceable)
            .OrderBy(unit => unit.EligiblePalletDefinitions.Count)
            .ThenByDescending(unit => unit.Elements.Count)
            .ThenBy(unit => unit.Elements.Min(element => element.MaxOtherElementsOnPallet))
            .ThenBy(unit => unit.Group.Mark is null ? 0 : 1)
            .ThenBy(unit => unit.Group.Mark, StringComparer.Ordinal)
            .ThenBy(unit => unit.Elements[0].Id, StringComparer.Ordinal)
            .ToArray();

        var loads = new List<PalletLoadCandidate>();

        for (var index = 0; index < units.Length; index++)
        {
            var unit = units[index];

            if (unit.MustBeAlone)
            {
                AddNewLoad(unit, units.Skip(index + 1), loads);
                continue;
            }

            var existingLoad = loads
                .Select((load, loadIndex) => new
                {
                    LoadIndex = loadIndex,
                    Result = TryAdd(load, unit)
                })
                .Where(candidate => candidate.Result.Candidate is not null)
                .Select(candidate => new
                {
                    candidate.LoadIndex,
                    Load = candidate.Result.Candidate!
                })
                .OrderBy(candidate => candidate.Load.PalletDefinition.SelectionWeight)
                .ThenByDescending(candidate => candidate.Load.Elements.Count)
                .ThenBy(candidate => candidate.Load.PalletDefinition.Id)
                .FirstOrDefault();

            if (existingLoad is not null)
            {
                loads[existingLoad.LoadIndex] = existingLoad.Load;
                continue;
            }

            AddNewLoad(unit, units.Skip(index + 1), loads);
        }

        return new OrderPalletPartition(loads, unplaceable);
    }

    private static PalletLoadCandidateBuildResult TryAdd(
        PalletLoadCandidate load,
        PalletPackingUnit unit)
    {
        return PalletLoadCandidateBuilder.TryCreate(
            load.Units.Append(unit).ToArray(),
            load.PalletDefinition);
    }

    private static void AddNewLoad(
        PalletPackingUnit unit,
        IEnumerable<PalletPackingUnit> remainingUnits,
        ICollection<PalletLoadCandidate> loads)
    {
        var remaining = remainingUnits.ToArray();
        var definition = unit.EligiblePalletDefinitions
            .Select(candidate => new
            {
                Definition = candidate,
                CompatibleRemainingUnitCount = unit.MustBeAlone
                    ? 0
                    : remaining.Count(otherUnit =>
                        PalletLoadCompatibility.Check([unit], otherUnit, candidate).IsCompatible)
            })
            .OrderByDescending(candidate => candidate.CompatibleRemainingUnitCount)
            .ThenBy(candidate => candidate.Definition.SelectionWeight)
            .ThenBy(candidate => candidate.Definition.Id)
            .Select(candidate => candidate.Definition)
            .First();

        var result = PalletLoadCandidateBuilder.TryCreate([unit], definition);
        if (result.Candidate is null)
        {
            throw new InvalidOperationException(
                $"Preprocessed packing unit could not be assigned to an eligible pallet: {result.Reason}");
        }

        loads.Add(result.Candidate);
    }
}

using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

public static class PalletLoadCandidateBuilder
{
    /// <summary>
    /// Checks hard pallet-level rules in order and only creates a load for column planning
    /// if each assigned element is eligible and its element-count constraint is satisfied.
    /// </summary>
    public static PalletLoadCandidateBuildResult TryCreate(
        IReadOnlyList<PalletPackingUnit> units,
        PalletDefinition palletDefinition)
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(palletDefinition);

        if (units.Count == 0)
        {
            return Invalid("A pallet load must contain at least one packing unit.");
        }

        var assignedUnits = new List<PalletPackingUnit>(units.Count);
        foreach (var unit in units)
        {
            var compatibility = PalletLoadCompatibility.Check(
                assignedUnits,
                unit,
                palletDefinition);

            if (!compatibility.IsCompatible)
            {
                return Invalid(compatibility.Reason!);
            }

            assignedUnits.Add(unit);
        }

        return new PalletLoadCandidateBuildResult(
            new PalletLoadCandidate(palletDefinition, assignedUnits.ToArray()),
            null);
    }

    private static PalletLoadCandidateBuildResult Invalid(string reason)
    {
        return new PalletLoadCandidateBuildResult(null, reason);
    }
}

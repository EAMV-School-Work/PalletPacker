using PalletPacker.Core.Entities;

namespace PalletPacker.Core.Optimization;

/// <summary>
/// A set of hard-compatible packing units assigned to one pallet definition, ready for column planning.
/// Instances are created by <see cref="PalletLoadCandidateBuilder"/> after compatibility checks pass.
/// </summary>
public sealed class PalletLoadCandidate
{
    internal PalletLoadCandidate(
        PalletDefinition palletDefinition,
        IReadOnlyList<PalletPackingUnit> units)
    {
        PalletDefinition = palletDefinition;
        Units = units;
        Elements = units.SelectMany(unit => unit.Elements).ToArray();
    }

    public PalletDefinition PalletDefinition { get; }
    public IReadOnlyList<PalletPackingUnit> Units { get; }
    public IReadOnlyList<Element> Elements { get; }
}

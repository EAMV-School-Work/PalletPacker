namespace PalletPacker.Core.Optimization;

public sealed record UnpackedElementFailure(string ElementId, string Reason)
{
    public string? Mark { get; init; }
    public PackingFailureKind Kind { get; init; }
    public IReadOnlyList<PackingFailureDetail> Blockers { get; init; } = Array.Empty<PackingFailureDetail>();
}

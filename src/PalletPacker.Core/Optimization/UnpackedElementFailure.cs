namespace PalletPacker.Core.Optimization;

public sealed record UnpackedElementFailure(string ElementId, string Reason)
{
    public string? Mark { get; init; }
    public PackingFailureKind Kind { get; init; }
}

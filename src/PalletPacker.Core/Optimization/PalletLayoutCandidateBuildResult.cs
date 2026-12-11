namespace PalletPacker.Core.Optimization;

public sealed record PalletLayoutCandidateBuildResult(
    PalletLayoutCandidate? Candidate,
    string? Reason)
{
    public bool IsValid => Candidate is not null;
    public PackingFailureKind FailureKind { get; init; }
    public IReadOnlyList<PackingFailureDetail> Failures { get; init; } = Array.Empty<PackingFailureDetail>();

    public static PalletLayoutCandidateBuildResult Success(PalletLayoutCandidate candidate) =>
        new(candidate, null);

    public static PalletLayoutCandidateBuildResult Failure(
        string reason,
        PackingFailureKind kind = PackingFailureKind.Layout) =>
        new(null, reason)
        {
            FailureKind = kind,
            Failures = [new PackingFailureDetail(kind, reason)]
        };
}

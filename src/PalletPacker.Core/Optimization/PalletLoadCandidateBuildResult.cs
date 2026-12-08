namespace PalletPacker.Core.Optimization;

public sealed record PalletLoadCandidateBuildResult(
    PalletLoadCandidate? Candidate,
    string? Reason)
{
    public bool IsValid => Candidate is not null;
}

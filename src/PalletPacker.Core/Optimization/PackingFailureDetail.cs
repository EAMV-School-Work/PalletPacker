namespace PalletPacker.Core.Optimization;

public sealed record PackingFailureDetail(
    PackingFailureKind Kind,
    string Message,
    string? PalletDefinitionName = null);

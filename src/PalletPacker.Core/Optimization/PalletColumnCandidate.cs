namespace PalletPacker.Core.Optimization;

/// <summary>
/// A provisional column arrangement for one set of elements, before fitting it to a pallet.
/// </summary>
public sealed record PalletColumnCandidate(
    int TargetColumnCount,
    IReadOnlyList<PalletColumn> Columns)
{
    public int ElementCount => Columns.Sum(column => column.Elements.Count);
    public bool HasLaidDownElement => Columns.Count == 1 &&
        Columns[0].Elements.Count == 1 && Columns[0].Elements[0].IsLaidDown;
    public decimal TotalWeightKg => Columns.Sum(column => column.WeightKg);
    public int MinimumColumnHeightMm => Columns.Count == 0 ? 0 : Columns.Min(column => column.HeightMm);
    public int MaximumColumnHeightMm => Columns.Count == 0 ? 0 : Columns.Max(column => column.HeightMm);
    public int ColumnHeightRangeMm => MaximumColumnHeightMm - MinimumColumnHeightMm;
    public decimal AverageColumnHeightMm => Columns.Count == 0
        ? 0m
        : Columns.Average(column => (decimal)column.HeightMm);
}

namespace PalletPacker.Core.Optimization;

public enum PackingFailureKind
{
    Layout,
    NoCompatiblePallet,
    ElementLimit,
    Stacking,
    PalletLength,
    ColumnLength,
    ColumnSpacing,
    PalletHeight,
    PalletWeight,
    HeightWidthRatio,
    ColumnWidth,
    ColumnRowWidth,
    MaxLayers,
    StackedElementWeight,
    StackedHeight,
    StackedElementOverhang,
    WeightOnSupportedElement
}

using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;

namespace SyntheticExcelGenerator.Templates;

public sealed class MultiTableTemplate : ExcelTemplate
{
    public override LayoutKind Kind => LayoutKind.MultiTable;
    protected override int PlaceItems(LayoutAugmenter layout, OrderItem[] items, int first)
    {
        int mid = (items.Length + 1) / 2;
        int next = layout.Table(first, items[..mid]);
        if (layout.Stacked)
        {
            layout.Sheet = "Details";
            next = 1;
        }
        return layout.Table(next + 1, items[mid..]);
    }
}

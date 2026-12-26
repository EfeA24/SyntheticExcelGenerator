using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;

namespace SyntheticExcelGenerator.Templates;

public sealed class VerticalTemplate : ExcelTemplate
{
    public override LayoutKind Kind => LayoutKind.Vertical;
    protected override int PlaceItems(LayoutAugmenter layout, OrderItem[] items, int first)
    {
        for (int f = 0; f < 6; f++)
        {
            int row = first + layout.Offset(f);
            layout.AddLabel(f, row, 1);
            for (int i = 0; i < items.Length; i++)
                layout.AddField(items[i], f, row, i + 2);
        }
        return first + 8;
    }
}

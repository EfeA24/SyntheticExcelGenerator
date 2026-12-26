using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;

namespace SyntheticExcelGenerator.Templates;

public sealed class IrregularTemplate : ExcelTemplate
{
    public override LayoutKind Kind => LayoutKind.Irregular;
    protected override int PlaceItems(LayoutAugmenter layout, OrderItem[] items, int first)
    {
        int row = first;
        foreach (var item in items)
        {
            int indent = layout.Random.Next(1, 4);
            for (int f = 0; f < 6; f++)
            {
                int offset = layout.Offset(f);
                int col = indent + offset % 4 * 2;
                layout.AddLabel(f, row + offset / 4, col);
                layout.AddField(item, f, row + offset / 4, col + 1);
            }
            row += layout.Random.Next(3, 5);
        }
        return row;
    }
}

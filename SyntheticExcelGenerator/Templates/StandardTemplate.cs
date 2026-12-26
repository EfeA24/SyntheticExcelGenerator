using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;

namespace SyntheticExcelGenerator.Templates;

public sealed class StandardTemplate : ExcelTemplate
{
    public override LayoutKind Kind => LayoutKind.Standard;
    protected override int PlaceItems(LayoutAugmenter layout, OrderItem[] items, int first)
        => layout.Table(first, items);
}

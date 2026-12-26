using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;

namespace SyntheticExcelGenerator.Templates;

public interface IExcelTemplate
{
    LayoutKind Kind { get; }
    List<CellMapping> Build(Order order, GeneratorSettings settings, DocumentPlan plan);
}

public abstract class ExcelTemplate : IExcelTemplate
{
    public abstract LayoutKind Kind { get; }

    public List<CellMapping> Build(Order order, GeneratorSettings settings, DocumentPlan plan)
    {
        var layout = new LayoutAugmenter(order, settings, plan);
        var first = layout.AddOrderHeader();
        var end = PlaceItems(layout, order.Items, first);
        layout.AddTotal(end);
        return layout.Finish();
    }

    protected abstract int PlaceItems(LayoutAugmenter layout, OrderItem[] items, int first);
}

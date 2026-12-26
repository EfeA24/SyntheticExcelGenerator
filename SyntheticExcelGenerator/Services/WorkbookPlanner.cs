using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Templates;

namespace SyntheticExcelGenerator.Services;

public sealed record WorkbookPlan(Order Order, List<CellMapping> Cells);

public sealed class WorkbookPlanner(ProductGenerator products, CustomerGenerator customers,
    OrderGenerator orders, SplitPlanner planner, IEnumerable<IExcelTemplate> templates)
{
    private readonly Dictionary<LayoutKind, IExcelTemplate> layouts = templates.ToDictionary(t => t.Kind);

    public Func<DocumentPlan, WorkbookPlan> Prepare(GeneratorSettings settings)
    {
        var stock = products.Generate(settings);
        var groups = customers.Generate(settings, planner.CustomerSplits(settings))
            .GroupBy(c => c.Split).ToDictionary(g => g.Key, g => g.ToArray());

        return plan =>
        {
            var order = orders.Generate(settings, plan, stock, groups[plan.Split]);
            return new(order, layouts[plan.Layout].Build(order, settings, plan));
        };
    }
}

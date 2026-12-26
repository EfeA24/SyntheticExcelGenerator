using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;
using SyntheticExcelGenerator.Templates;

namespace SyntheticExcelGenerator.Tests;

public class TemplateTests
{
    [Fact]
    public void LayoutsRespectMergesHeadersAndItemCounts()
    {
        IExcelTemplate[] templates = [new StandardTemplate(), new VerticalTemplate(), new IrregularTemplate(), new MultiTableTemplate()];
        var settings = new GeneratorSettings { StockCount = 10, MinItems = 150, Merge = 100, MissingHeader = 100 };
        var stock = new ProductGenerator().Generate(settings);
        foreach (var template in templates)
        foreach (int family in Enumerable.Range(1, 10))
        {
            var plan = new DocumentPlan(1, "train", template.Kind, family, 42);
            var order = new OrderGenerator().Generate(settings, plan, stock, [new(1, "Firma", "tr", "TRY", "train")]);
            var cells = template.Build(order, settings, plan);
            Assert.Equal(cells.Count, cells.DistinctBy(c => (c.Sheet, c.Address)).Count());
            Assert.Contains(cells, c => c.MergeRange != null);
            Assert.Equal(900, cells.Count(c => c.RecordId != null));
            int tables = template.Kind switch { LayoutKind.MultiTable => 2, LayoutKind.Irregular => 150, _ => 1 };
            Assert.Equal(1 + 5 * tables, cells.Count(c => c.Label == "HEADER"));
            Assert.Equal(template.Kind == LayoutKind.MultiTable && family > 5 ? 2 : 1, cells.Select(c => c.Sheet).Distinct().Count());
        }
    }
}

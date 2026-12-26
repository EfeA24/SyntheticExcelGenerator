using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;

namespace SyntheticExcelGenerator.Tests;

public class OrderGeneratorTests
{
    [Fact]
    public void RepeatableLinesHaveDistinctIdsAndRoundedTotals()
    {
        var settings = new GeneratorSettings { MinItems = 2, MaxItems = 2 };
        var plan = new DocumentPlan(1, "train", LayoutKind.Standard, 1, 42);
        Product product = new(1, "MRB-001", "Mermer", ["Marble"], "m²", 80, ItemType.Material);
        var generator = new OrderGenerator();
        Order Generate() => generator.Generate(settings, plan, [product], [new(1, "Firma", "tr", "TRY", "train")]);
        var first = Generate();
        Assert.Equal(Generate().Items, first.Items);
        Assert.NotEqual(first.Items[0].RecordId, first.Items[1].RecordId);
        Assert.Equal(1000m, new OrderItem("L1", product, 12.5m, 80m).LineTotal);
        Assert.Equal(1.01m, new OrderItem("L2", product, 0.5m, 2.01m).LineTotal);
    }
}

using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;

namespace SyntheticExcelGenerator.Tests;

public class SplitPlannerTests
{
    [Fact]
    public void DefaultPlanIsExactAndDisjoint()
    {
        var settings = new GeneratorSettings();
        var planner = new SplitPlanner();
        var docs = planner.Plan(settings);
        Assert.Equal(10000, docs.Length);
        Assert.Equal(4000, docs.Count(d => d.Layout == LayoutKind.Standard));
        Assert.Equal(8000, docs.Count(d => d.Split == "train"));
        Assert.Equal(1000, docs.Count(d => d.Split == "validation"));
        Assert.Equal(1000, docs.Count(d => d.Split == "test"));
        var families = docs.GroupBy(d => d.TemplateFamily);
        Assert.Equal(40, families.Count());
        foreach (var group in families)
        {
            Assert.Single(group.Select(d => d.Split).Distinct());
            Assert.Equal(group.First().Layout == LayoutKind.Standard ? 400 : 200, group.Count());
        }
        var clients = new CustomerGenerator().Generate(settings, planner.CustomerSplits(settings));
        Assert.Equal(100, clients.DistinctBy(c => c.Id).Count());
        Assert.Equal(80, clients.Count(c => c.Split == "train"));
        Assert.Equal(10, clients.Count(c => c.Split == "test"));
    }

    [Theory]
    [InlineData(1, 0, 0, 100)]
    [InlineData(13, 1, 1, 98)]
    [InlineData(103, 72, 16, 12)]
    public void RemaindersDoNotLoseDocuments(int count, int train, int validation, int test)
    {
        var settings = new GeneratorSettings { Count = count, Train = train, Validation = validation, Test = test };
        var docs = new SplitPlanner().Plan(settings);
        Assert.Equal(count, docs.Length);
        Assert.All(docs.GroupBy(d => d.TemplateFamily), g => Assert.Single(g.Select(d => d.Split).Distinct()));
    }
}

using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed class OrderGenerator
{
    public Order Generate(GeneratorSettings settings, DocumentPlan plan, Product[] stock, Customer[] customers)
    {
        var random = new Random(plan.Seed);
        var customer = customers[random.Next(customers.Length)];
        var count = random.Next(settings.MinItems, settings.MaxItems + 1);
        var items = new OrderItem[count];
        for (int i = 0; i < count; i++)
        {
            var product = stock[random.Next(stock.Length)];
            decimal quantity = product.Unit == "adet" ? random.Next(1, 101) : random.Next(1, 10001) / 100m;
            var price = Math.Round(product.ReferencePrice * random.Next(85, 116) / 100m, 2);
            items[i] = new($"L{i + 1}", product, quantity, price);
        }
        return new($"PO-{plan.Number:D6}", new DateOnly(2023, 1, 1).AddDays(random.Next(1096)), customer, items);
    }
}

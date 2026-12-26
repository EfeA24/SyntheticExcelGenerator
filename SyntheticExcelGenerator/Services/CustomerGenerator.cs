using Bogus;
using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed class CustomerGenerator
{
    public Customer[] Generate(GeneratorSettings settings, string[] splits)
    {
        var tr = new Faker("tr") { Random = new Randomizer(settings.Seed) };
        var en = new Faker("en") { Random = new Randomizer(settings.Seed) };
        var random = new Random(settings.Seed);
        return splits.Select((split, i) =>
        {
            var turkish = settings.Language == Language.Turkish ||
                (settings.Language == Language.Mixed && random.Next(2) == 0);
            var company = (turkish ? tr : en).Company.CompanyName();
            return new Customer(i + 1, $"{company} {i + 1:D3}", turkish ? "tr" : "en",
                turkish ? "TRY" : "USD", split);
        }).ToArray();
    }
}

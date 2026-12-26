using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed class ProductGenerator
{
    private static readonly (string Name, string Alias, string Unit)[] Catalog =
    [
        ("Çelik profil", "Steel profile", "m"), ("Masa tablası", "Table top", "adet"),
        ("Seramik karo", "Ceramic tile", "m²"), ("Panel kapı", "Panel door", "adet"),
        ("Mermer levha", "Marble slab", "m²"), ("Alüminyum külçe", "Aluminium ingot", "kg"),
        ("Çam kereste", "Pine timber", "m³"), ("Kireç taşı", "Limestone", "kg")
    ];

    public Product[] Generate(GeneratorSettings settings)
    {
        var random = new Random(settings.Seed);
        return Enumerable.Range(1, settings.StockCount).Select(id =>
        {
            var material = id % 2 == 0;
            var (name, alias, unit) = Catalog[random.Next(4) + (material ? 4 : 0)];
            var variant = $"{(char)('A' + random.Next(26))}{id:D3}";
            var code = (material ? "HM-" : "UR-") + id.ToString("D5");
            return new Product(id, code, $"{name} {variant}", [$"{alias} {variant}", $"{variant} {name}"],
                unit, random.Next(500, 250001) / 100m, material ? ItemType.Material : ItemType.Product);
        }).ToArray();
    }
}

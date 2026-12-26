namespace SyntheticExcelGenerator.Models;

public enum ItemType { Product, Material }
public sealed record Product(int Id, string Code, string Name, string[] Aliases,
    string Unit, decimal ReferencePrice, ItemType ItemType);

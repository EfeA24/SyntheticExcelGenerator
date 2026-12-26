namespace SyntheticExcelGenerator.Models;

public sealed record Order(string Number, DateOnly Date, Customer Customer, OrderItem[] Items)
{
    public decimal Total => Items.Sum(x => x.LineTotal);
}

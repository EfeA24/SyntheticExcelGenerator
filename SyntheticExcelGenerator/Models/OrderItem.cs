namespace SyntheticExcelGenerator.Models;

public sealed record OrderItem(string RecordId, Product Product, decimal Quantity, decimal UnitPrice)
{
    public decimal LineTotal => Math.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);
}

using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed class LayoutAugmenter
{
    private static readonly string[] Labels =
        ["PRODUCT_CODE", "PRODUCT_NAME", "QUANTITY", "UNIT", "UNIT_PRICE", "LINE_TOTAL"];
    private static readonly string[][] Captions =
    [
        ["Ürün Kodu", "Ürün Adı", "Miktar", "Birim", "Birim Fiyat", "Tutar"],
        ["Stok Kodu", "Açıklama", "Sipariş Miktarı", "Ölçü", "Fiyat", "Satır Toplamı"],
        ["Product Code", "Product Name", "Quantity", "Unit", "Unit Price", "Amount"],
        ["SKU", "Description", "Qty", "UOM", "Price", "Line Total"]
    ];
    private readonly List<CellMapping> cells = [];
    private readonly Order order;
    private readonly int[] fields = [0, 1, 2, 3, 4, 5];
    private readonly string[] captions;
    private readonly int gapAfter, missing, noisyItem, top, mergeSpan;
    private readonly string money;
    private bool Turkish => order.Customer.Language == "tr";
    public Random Random { get; }
    public string Sheet { get; set; } = "Orders";
    public bool Stacked { get; }

    public LayoutAugmenter(Order order, GeneratorSettings settings, DocumentPlan plan)
    {
        this.order = order;
        Random = new Random(plan.Seed ^ 0x519AC);
        // Two order header structures × five field group boundaries per layout.
        Stacked = plan.Family > 5;
        gapAfter = (plan.Family - 1) % 5;
        top = Random.Next(1, 5);
        captions = Captions[(Turkish ? 0 : 2) + Random.Next(2)];
        missing = Random.Next(100) < settings.MissingHeader ? Random.Next(6) : -1;
        noisyItem = Random.Next(100) < settings.Noise ? Random.Next(order.Items.Length) : -1;
        mergeSpan = Random.Next(100) < settings.Merge ? 3 : 1;
        money = Random.Next(2) == 0 ? "#,##0.00" : "0.00";
        Random.Shuffle(fields);
    }

    public int AddOrderHeader()
    {
        cells.Add(new(Sheet, top, 1, Turkish ? "Sipariş Formu" : "Purchase Order", "HEADER", Span: mergeSpan));
        cells.Add(new(Sheet, top + 1, 1, order.Customer.Name, "CUSTOMER", Span: mergeSpan));
        cells.Add(new(Sheet, top + 2, 1, order.Number, "ORDER_NUMBER"));
        cells.Add(new(Sheet, top + (Stacked ? 3 : 2), Stacked ? 1 : 2, order.Date, "DATE", Format: "yyyy-mm-dd"));
        cells.Add(new(Sheet, top + (Stacked ? 4 : 2), Stacked ? 1 : 3, order.Customer.Currency, "OTHER"));
        return top + (Stacked ? 6 : 4);
    }

    public int Offset(int f) => f > gapAfter ? f + 1 : f;

    public int Table(int row, OrderItem[] items)
    {
        for (int f = 0; f < 6; f++)
        {
            int col = Offset(f) + 1;
            AddLabel(f, row, col);
            for (int i = 0; i < items.Length; i++)
                AddField(items[i], f, row + i + 1, col);
        }
        return row + items.Length + 2;
    }

    public void AddLabel(int f, int row, int column)
    {
        if (f != missing) cells.Add(new(Sheet, row, column, captions[fields[f]], "HEADER"));
    }

    public void AddField(OrderItem item, int f, int row, int column)
    {
        var p = item.Product;
        int field = fields[f];
        object value = field switch
        {
            0 => noisyItem >= 0 && order.Items[noisyItem] == item ? p.Code.Replace('-', ' ') : p.Code,
            1 => Turkish ? p.Name : p.Aliases[0],
            2 => item.Quantity,
            3 => !Turkish && p.Unit == "adet" ? "pcs" : p.Unit,
            4 => item.UnitPrice,
            _ => item.LineTotal
        };
        cells.Add(new(Sheet, row, column, value, Labels[field], item.RecordId, p.Id,
            Format: field >= 4 ? money : field == 2 ? "0.00" : null));
    }

    public void AddTotal(int row)
    {
        cells.Add(new(Sheet, row, 1, Turkish ? "Genel Toplam" : "Grand Total", "OTHER"));
        cells.Add(new(Sheet, row, 2, order.Total, "TOTAL_PRICE", Format: money));
    }

    public List<CellMapping> Finish()
    {
        var occupied = new HashSet<(string, int, int)>();
        foreach (var c in cells)
            for (int offset = 0; offset < c.Span; offset++)
                if (!occupied.Add((c.Sheet, c.Row, c.Column + offset)))
                    throw new InvalidDataException($"Hücre çakışması: {c.Sheet} {c.Address}");
        return cells.OrderBy(c => c.Sheet == "Orders" ? 0 : 1).ThenBy(c => c.Row).ThenBy(c => c.Column).ToList();
    }
}

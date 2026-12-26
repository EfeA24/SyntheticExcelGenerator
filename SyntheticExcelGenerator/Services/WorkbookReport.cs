using ClosedXML.Excel;
using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

// Supporting workbooks are built only when downloaded. The selected directory contains only paired data.
public sealed class WorkbookReport(ProductGenerator products, CustomerGenerator customers, SplitPlanner planner)
{
    public byte[] Create(GenerationJob job)
    {
        using var book = new XLWorkbook();
        var run = book.AddWorksheet("Üretim");
        run.ColumnWidth = 38;
        run.Cell(1, 1).Value = "İş kimliği";
        run.Cell(1, 2).Value = job.Status.Id.ToString();
        run.Cell(2, 1).Value = "Durum";
        run.Cell(2, 2).Value = job.Status.State;
        int row = 3;
        foreach (var property in typeof(GeneratorSettings).GetProperties().Where(p => p.CanWrite))
        {
            run.Cell(row, 1).Value = property.Name;
            run.Cell(row++, 2).Value = property.GetValue(job.Settings)?.ToString();
        }
        if (job.Entries.Count > 0)
        {
            var sheet = book.AddWorksheet("Dosyalar");
            sheet.Cell(1, 1).InsertTable(job.Entries);
            sheet.ColumnWidth = 20;
            sheet.Columns(2, 3).Width = 70;
            sheet.SheetView.FreezeRows(1);
        }
        if (job.Errors.Count > 0)
        {
            var errors = book.AddWorksheet("Hatalar");
            errors.ColumnWidth = 100;
            errors.Cell(1, 1).InsertData(job.Errors);
        }
        return Save(book);
    }

    public byte[] Catalog(GeneratorSettings settings)
    {
        using var book = new XLWorkbook();
        var stock = products.Generate(settings);
        var sheet = book.AddWorksheet("Stok");
        sheet.Cell(1, 1).InsertTable(stock.Select(p => new
        {
            p.Id, p.Code, p.Name, Aliases = string.Join(" / ", p.Aliases), p.Unit, p.ReferencePrice, Type = p.ItemType.ToString()
        }));
        sheet.ColumnWidth = 24;
        sheet.Column(4).Width = 60;
        var clients = book.AddWorksheet("Müşteriler");
        clients.Cell(1, 1).InsertTable(customers.Generate(settings, planner.CustomerSplits(settings)));
        clients.ColumnWidth = 20;
        clients.Column(2).Width = 55;
        return Save(book);
    }

    private static byte[] Save(XLWorkbook book)
    {
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }
}

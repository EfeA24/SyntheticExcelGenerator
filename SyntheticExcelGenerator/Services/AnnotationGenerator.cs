using System.Text.Json;
using System.Globalization;
using ClosedXML.Excel;
using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed class AnnotationGenerator
{
    public const string SheetName = "Etiketler";
    public static readonly string[] Headers =
        ["sheet", "cell", "value", "label", "record_id", "product_id", "merge_range"];

    public void Write(string path, List<CellMapping> plan, AnnotationFormat format, string excelName)
    {
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        Write(file, plan, format, excelName);
    }

    public void Write(Stream output, List<CellMapping> plan, AnnotationFormat format, string excelName)
    {
        if (format == AnnotationFormat.Json)
        {
            JsonSerializer.Serialize(output, DocumentAnnotation.Create(excelName, plan), DocumentAnnotation.Options);
            return;
        }
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet(SheetName);
        int[] widths = [16, 12, 42, 22, 14, 15, 18];
        for (int i = 0; i < Headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = Headers[i];
            sheet.Column(i + 1).Width = widths[i];
        }
        var header = sheet.Range(1, 1, 1, Headers.Length);
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#176457");
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        int row = 2;
        foreach (var c in plan)
        {
            sheet.Cell(row, 1).Value = c.Sheet;
            sheet.Cell(row, 2).Value = c.Address;
            sheet.Cell(row, 3).Value = c.Value switch
            {
                DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                decimal n => n,
                string s => s,
                _ => throw new InvalidDataException(c.Address)
            };
            sheet.Cell(row, 4).Value = c.Label;
            if (c.RecordId != null) sheet.Cell(row, 5).Value = c.RecordId;
            if (c.ProductId != null) sheet.Cell(row, 6).Value = c.ProductId.Value;
            if (c.MergeRange != null) sheet.Cell(row, 7).Value = c.MergeRange;
            row++;
        }
        sheet.Range(1, 1, row - 1, Headers.Length).SetAutoFilter();
        book.SaveAs(output);
    }
}

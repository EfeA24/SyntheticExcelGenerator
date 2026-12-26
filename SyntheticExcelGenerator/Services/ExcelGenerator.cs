using ClosedXML.Excel;
using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed class ExcelGenerator
{
    public void Write(string path, List<CellMapping> plan)
    {
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        Write(file, plan);
    }

    public void Write(Stream output, List<CellMapping> plan)
    {
        using var workbook = new XLWorkbook();
        foreach (var group in plan.GroupBy(c => c.Sheet))
        {
            var sheet = workbook.AddWorksheet(group.Key);
            sheet.ColumnWidth = 17;
            sheet.RowHeight = 19;
            var widths = new Dictionary<int, int>();
            foreach (var c in group)
            {
                var cell = sheet.Cell(c.Row, c.Column);
                if (c.Span > 1)
                    sheet.Range(c.MergeRange!).Merge();
                switch (c.Value)
                {
                    case DateOnly date: cell.Value = date.ToDateTime(TimeOnly.MinValue); break;
                    case decimal number: cell.Value = number; break;
                    case string text:
                        cell.Value = text;
                        var width = Math.Min(80, (text.Length + 6) / c.Span);
                        if (width > widths.GetValueOrDefault(c.Column, 17)) widths[c.Column] = width;
                        break;
                    default: throw new InvalidDataException(c.Address);
                }
                if (c.Format != null) cell.Style.NumberFormat.Format = c.Format;
                if (c.Label == "HEADER")
                {
                    cell.Style.Font.Bold = true;
                    cell.Style.Font.FontColor = XLColor.White;
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#176457");
                }
                else if (c.Label == "TOTAL_PRICE")
                {
                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#D8F2E9");
                }
            }
            foreach (var (col, width) in widths) sheet.Column(col).Width = width;
        }
        workbook.SaveAs(output);
    }
}

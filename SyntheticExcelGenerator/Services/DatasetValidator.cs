using System.Text.Json;
using System.Globalization;
using ClosedXML.Excel;
using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed class DatasetValidator
{
    public void Validate(string excelPath, string labelPath, Order order, List<CellMapping> plan)
    {
        string id = Path.GetFileNameWithoutExtension(excelPath);
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException($"{id}: {message}");
        }

        using var orderStream = File.OpenRead(excelPath);
        using var labelStream = File.OpenRead(labelPath);
        using var workbook = new XLWorkbook(orderStream);
        string name = Path.GetFileName(excelPath);
        if (name.EndsWith(".part", StringComparison.Ordinal)) name = name[..^5];
        if (labelPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
            labelPath.EndsWith(".json.part", StringComparison.OrdinalIgnoreCase))
        {
            using var actual = JsonDocument.Parse(labelStream);
            var expected = JsonSerializer.SerializeToElement(DocumentAnnotation.Create(name, plan), DocumentAnnotation.Options);
            Check(JsonElement.DeepEquals(actual.RootElement, expected), "JSON hücre etiketleri veya değerler hatalı.");
        }
        else
        {
            ValidateLabelWorkbook(labelStream, plan, Check);
        }
        var groups = plan.GroupBy(c => c.Sheet).ToArray();
        Check(workbook.Worksheets.Count == groups.Length, "Sayfa sayısı hatalı.");
        foreach (var group in groups)
        {
            var sheet = workbook.Worksheet(group.Key);
            var merges = sheet.MergedRanges.Select(r => r.RangeAddress.ToString()).ToHashSet();
            Check(sheet.CellsUsed(XLCellsUsedOptions.Contents).Count() == group.Count(),
                $"{group.Key} hücre sayısı hatalı.");
            Check(merges.SetEquals(group.Where(c => c.Span > 1).Select(c => c.MergeRange)), "Birleşim aralığı hatalı.");
            foreach (var c in group)
            {
                var cell = sheet.Cell(c.Row, c.Column);
                var address = $"{group.Key}!{c.Address}";
                Check(Matches(cell, c.Value), $"Değer veya tür hatalı ({address}).");

            }
        }
        var lines = plan.Where(c => c.RecordId != null).ToLookup(c => c.RecordId);
        Check(lines.Count == order.Items.Length && order.Items.DistinctBy(x => x.RecordId).Count() == lines.Count,
            "Kalem sayısı hatalı.");
        foreach (var item in order.Items)
        {
            var fields = lines[item.RecordId].ToDictionary(c => c.Label);
            var p = item.Product;
            Check(fields.Count == 6 && fields.Values.All(c => c.ProductId == p.Id) &&
                ((string)fields["PRODUCT_CODE"].Value).Replace(' ', '-') == p.Code &&
                ((string)fields["PRODUCT_NAME"].Value == p.Name || p.Aliases.Contains((string)fields["PRODUCT_NAME"].Value)) &&
                (string)fields["UNIT"].Value == (p.Unit == "adet" && order.Customer.Language == "en" ? "pcs" : p.Unit) &&
                (decimal)fields["QUANTITY"].Value == item.Quantity &&
                (decimal)fields["UNIT_PRICE"].Value == item.UnitPrice &&
                (decimal)fields["LINE_TOTAL"].Value == item.LineTotal, $"Kalem tutarsız ({item.RecordId}).");
        }
        Check((decimal)plan.Single(c => c.Label == "TOTAL_PRICE").Value == order.Total, "Genel toplam hatalı.");
    }

    private static void ValidateLabelWorkbook(Stream labelStream, List<CellMapping> plan, Action<bool, string> Check)
    {
        using var labels = new XLWorkbook(labelStream);
        var data = labels.Worksheet(AnnotationGenerator.SheetName);
        var headers = AnnotationGenerator.Headers;
        Check(labels.Worksheets.Count == 1 && data.LastRowUsed()?.RowNumber() == plan.Count + 1 &&
            data.LastColumnUsed()?.ColumnNumber() == headers.Length, "Etiket tablosunun boyutu hatalı.");
        for (int i = 0; i < headers.Length; i++)
            Check(data.Cell(1, i + 1).GetString() == headers[i], "Etiket başlığı hatalı.");
        int row = 2;
        foreach (var c in plan)
        {
            var address = $"{c.Sheet}!{c.Address}";
            Check(data.Cell(row, 1).GetString() == c.Sheet && data.Cell(row, 2).GetString() == c.Address &&
                data.Cell(row, 4).GetString() == c.Label && data.Cell(row, 5).GetString() == (c.RecordId ?? "") &&
                data.Cell(row, 6).GetString() == (c.ProductId?.ToString() ?? "") &&
                data.Cell(row, 7).GetString() == (c.MergeRange ?? ""), $"Etiket hatalı ({address}).");
            object labelValue = c.Value is DateOnly date
                ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : c.Value;
            Check(Matches(data.Cell(row, 3), labelValue), $"Değer veya tür hatalı ({address}).");
            row++;
        }
    }

    private static bool Matches(IXLCell cell, object expected) => !cell.HasFormula && expected switch
    {
        string text => cell.DataType == XLDataType.Text && cell.GetString() == text,
        decimal number => cell.DataType == XLDataType.Number && (decimal)cell.GetDouble() == number,
        DateOnly date => cell.DataType == XLDataType.DateTime && cell.GetDateTime() == date.ToDateTime(TimeOnly.MinValue),
        _ => false
    };
}

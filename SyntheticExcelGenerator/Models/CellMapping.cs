using ClosedXML.Excel;

namespace SyntheticExcelGenerator.Models;

public sealed record CellMapping(string Sheet, int Row, int Column, object Value, string Label,
    string? RecordId = null, int? ProductId = null, int Span = 1, string? Format = null)
{
    public string Address => XLHelper.GetColumnLetterFromNumber(Column) + Row;
    public string? MergeRange => Span == 1 ? null
        : $"{Address}:{XLHelper.GetColumnLetterFromNumber(Column + Span - 1)}{Row}";
}

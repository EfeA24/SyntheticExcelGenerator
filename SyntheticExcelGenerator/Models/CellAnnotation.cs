using System.Text.Json;
using System.Text.Json.Serialization;

namespace SyntheticExcelGenerator.Models;

public sealed record CellAnnotation(string Cell, object Value, string Label,
    [property: JsonPropertyName("record_id")] string? RecordId,
    [property: JsonPropertyName("merge_range")] string? MergeRange, int? ProductId);

public sealed record SheetAnnotation(string Name, CellAnnotation[] Cells)
{
    public static SheetAnnotation[] From(List<CellMapping> cells) =>
        cells.GroupBy(c => c.Sheet).Select(g => new SheetAnnotation(g.Key,
            g.Select(c => new CellAnnotation(c.Address, c.Value, c.Label, c.RecordId, c.MergeRange, c.ProductId))
                .ToArray())).ToArray();
}

public sealed record DocumentAnnotation(string SchemaVersion, string DocumentId, string File, SheetAnnotation[] Sheets)
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static DocumentAnnotation Create(string excelName, List<CellMapping> cells) =>
        new("1.0", Path.GetFileNameWithoutExtension(excelName), excelName, SheetAnnotation.From(cells));
}

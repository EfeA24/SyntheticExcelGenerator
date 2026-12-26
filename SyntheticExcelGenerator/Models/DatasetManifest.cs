namespace SyntheticExcelGenerator.Models;

public sealed record DocumentPlan(int Number, string Split, LayoutKind Layout, int Family, int Seed)
{
    public string DocumentId => $"order_{Number:D5}";
    public string TemplateFamily => $"{Layout}-{Family:D2}";
    public string Folder => Split switch
    {
        "train" or "test" => Split,
        "validation" => "val",
        "preview" => "",
        _ => throw new InvalidDataException($"Bilinmeyen bölüm: {Split}")
    };
}

public sealed record ManifestEntry(string DocumentId, string Excel, string Annotation,
    string Split, string TemplateFamily, int CustomerId, int Seed, bool Validated)
{
    public static ManifestEntry Create(Guid jobId, DocumentPlan plan, Order order, AnnotationFormat format,
        bool legacyFlatLayout = false)
    {
        var name = $"{plan.Split}_{jobId:N}_{plan.DocumentId}.xlsx";
        var label = format == AnnotationFormat.Json ? Path.ChangeExtension(name, ".json") : name;
        var subfolder = legacyFlatLayout || plan.Folder.Length == 0 ? "" : plan.Folder + "/";
        return new(plan.DocumentId, $"Exceller/{subfolder}{name}", $"Etiketler/{subfolder}{label}", plan.Split,
            plan.TemplateFamily, order.Customer.Id, plan.Seed, true);
    }
}

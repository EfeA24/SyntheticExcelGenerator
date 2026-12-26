using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SyntheticExcelGenerator.Models;

public enum LayoutKind { Mixed, Standard, Vertical, Irregular, MultiTable }
public enum AnnotationFormat { Json, Excel }
public enum Language { Mixed, Turkish, English }

public sealed record GeneratorSettings : IValidatableObject
{
    [Range(1, 10000)] public int Count { get; init; } = 10000;
    public int Seed { get; init; } = 42;
    [Range(1, 150)] public int MinItems { get; init; } = 1;
    [Range(1, 150)] public int MaxItems { get; init; } = 150;
    [Range(2, 50000)] public int StockCount { get; init; } = 5000;
    [Range(3, 5000)] public int CustomerCount { get; init; } = 100;
    public LayoutKind Layout { get; init; }
    public AnnotationFormat LabelFormat { get; init; } = AnnotationFormat.Json;
    public Language Language { get; init; }
    [Range(0, 100)] public int Noise { get; init; } = 15;
    [Range(0, 100)] public int Merge { get; init; } = 20;
    [Range(0, 100)] public int MissingHeader { get; init; } = 10;
    [Range(0, 100)] public int Train { get; init; } = 80;
    [Range(0, 100)] public int Validation { get; init; } = 10;
    [Range(0, 100)] public int Test { get; init; } = 10;
    public bool Preview { get; init; }
    [JsonIgnore] public int Target => Preview ? 1 : Count;
    [JsonIgnore] public int[] Ratios => [Train, Validation, Test];

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!Enum.IsDefined(Layout) || !Enum.IsDefined(Language) || !Enum.IsDefined(LabelFormat))
            yield return new("Geçerli bir şablon, dil ve etiket biçimi seçin.");
        if (MinItems > MaxItems)
            yield return new("En az kalem sayısı en fazla kalem sayısını aşamaz.");
        if (!Preview && Train + Validation + Test != 100)
            yield return new("Eğitim, doğrulama ve test oranlarının toplamı %100 olmalı.");
    }
}

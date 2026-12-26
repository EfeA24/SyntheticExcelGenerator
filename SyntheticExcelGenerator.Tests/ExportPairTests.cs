using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;
using SyntheticExcelGenerator.Templates;

namespace SyntheticExcelGenerator.Tests;

public class ExportPairTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(6, 100)]
    public void TwoItemRoundTripDetectsShiftedAddress(int family, int merge)
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var settings = new GeneratorSettings { MinItems = 2, MaxItems = 2, Merge = merge, StockCount = 10 };
            var plan = new DocumentPlan(1, "train", LayoutKind.Standard, family, 42);
            var order = new OrderGenerator().Generate(settings, plan, new ProductGenerator().Generate(settings),
                [new Customer(1, "Örnek", "tr", "TRY", "train")]);
            var cells = new StandardTemplate().Build(order, settings, plan);
            var excel = Path.Combine(dir.FullName, "order_00001.xlsx");
            var labels = Path.Combine(dir.FullName, "labels.xlsx");
            new ExcelGenerator().Write(excel, cells);
            new AnnotationGenerator().Write(labels, cells, AnnotationFormat.Excel, Path.GetFileName(excel));
            var validator = new DatasetValidator();
            validator.Validate(excel, labels, order, cells);
            using (var book = new ClosedXML.Excel.XLWorkbook(labels))
            {
                var data = book.Worksheet("Etiketler");
                Assert.Equal(6, data.Column(5).CellsUsed().Count(c => c.GetString() == "L1"));
                Assert.Equal(6, data.Column(5).CellsUsed().Count(c => c.GetString() == "L2"));
                data.Cell(2, 2).Value = "Z999";
                book.Save();
            }
            Assert.Throws<InvalidDataException>(() => validator.Validate(excel, labels, order, cells));

            var json = Path.Combine(dir.FullName, "order_00001.json");
            new AnnotationGenerator().Write(json, cells, AnnotationFormat.Json, Path.GetFileName(excel));
            validator.Validate(excel, json, order, cells);
            var doc = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(json))!;
            Assert.Equal("order_00001.xlsx", doc["file"]!.GetValue<string>());
            var rows = doc["sheets"]![0]!["cells"]!.AsArray();
            Assert.Equal(6, rows.Count(c => c!["record_id"]?.GetValue<string>() == "L1"));
            rows[0]!["cell"] = "Z999";
            File.WriteAllText(json, doc.ToJsonString());
            Assert.Throws<InvalidDataException>(() => validator.Validate(excel, json, order, cells));
        }
        finally { dir.Delete(true); }
    }
}

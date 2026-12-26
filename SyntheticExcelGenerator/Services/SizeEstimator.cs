using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed record SizeEstimate(long OrderBytes, long LabelBytes, long RequiredBytes, long AvailableBytes)
{
    public long EstimatedBytes => OrderBytes + LabelBytes;
    public bool EnoughSpace => AvailableBytes >= RequiredBytes;
}

public sealed class SizeEstimator(SplitPlanner planner, WorkbookPlanner workbooks, ExcelGenerator excel,
    AnnotationGenerator annotations, OutputFolders folders)
{
    public SizeEstimate Estimate(GeneratorSettings settings, string directory, CancellationToken token)
    {
        var plans = planner.Plan(settings);
        // Small runs use the actual line counts. For larger runs, sample each layout at the mean line count.
        int mean = (settings.MinItems + settings.MaxItems + 1) / 2;
        bool small = plans.Length <= 8;
        var build = workbooks.Prepare(small ? settings : settings with { MinItems = mean, MaxItems = mean });
        long orders = 0, labels = 0;
        foreach (var group in plans.GroupBy(p => p.Layout))
        {
            var docs = group.ToArray();
            int samples = small ? docs.Length : Math.Min(2, docs.Length);
            long orderSample = 0, labelSample = 0;
            for (int i = 0; i < samples; i++)
            {
                token.ThrowIfCancellationRequested();
                var plan = docs[i == 0 ? 0 : ^1];
                var cells = build(plan).Cells;
                using var workbook = new MemoryStream();
                using var annotation = new MemoryStream();
                excel.Write(workbook, cells);
                var file = $"{plan.Split}_{Guid.Empty:N}_{plan.DocumentId}.xlsx";
                annotations.Write(annotation, cells, settings.LabelFormat, file);
                orderSample += workbook.Length;
                labelSample += annotation.Length;
            }
            orders += orderSample * docs.Length / samples;
            labels += labelSample * docs.Length / samples;
        }
        // Include the two output roots and every split, even when a split has no files.
        long bytes = orders + labels;
        long required = bytes + bytes / 5 + 4096L * (plans.Length * 2 + OutputFolders.DirectoryCount);
        return new(orders, labels, required, folders.Available(directory));
    }
}

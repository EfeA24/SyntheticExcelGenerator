using System.Xml.Serialization;
using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed record DatasetOptions(string StateRoot, int MaxDocuments);

public sealed class PendingRun
{
    public bool SplitFolders { get; set; }
    public string Directory { get; set; } = "";
    public GeneratorSettings Settings { get; set; } = new();
}

public sealed class DatasetGenerator(DatasetOptions options, OutputFolders folders, SplitPlanner planner,
    WorkbookPlanner workbooks, ExcelGenerator excel, AnnotationGenerator annotations,
    DatasetValidator validator, ILogger<DatasetGenerator> logger)
{
    private static readonly XmlSerializer Journal = new(typeof(PendingRun));

    public string Run(GenerationJob job, CancellationToken token)
    {
        var directory = folders.Validate(job.OutputDirectory);
        job.Begin(directory);
        token.ThrowIfCancellationRequested();
        folders.CreateDestinations(directory);

        // Crash recovery metadata is kept outside the selected output folders.
        Directory.CreateDirectory(options.StateRoot);
        string pending = Path.Combine(options.StateRoot, $"{job.Status.Id:D}.pending");
        using (var file = new FileStream(pending, FileMode.CreateNew, FileAccess.Write))
            Journal.Serialize(file, new PendingRun { Directory = directory, Settings = job.Settings, SplitFolders = true });
        try
        {
            Process(job, false, token);
            return job.Status.Failed > 0 ? "CompletedWithErrors" : "Completed";
        }
        finally
        {
            File.Delete(pending);
        }
    }

    private void Process(GenerationJob job, bool recover, CancellationToken token, bool legacyFlatLayout = false)
    {
        var build = workbooks.Prepare(job.Settings);
        foreach (var plan in planner.Plan(job.Settings))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var book = build(plan);
                var entry = ManifestEntry.Create(job.Status.Id, plan, book.Order, job.Settings.LabelFormat, legacyFlatLayout);
                var order = Path.Combine(job.OutputDirectory, entry.Excel);
                var label = Path.Combine(job.OutputDirectory, entry.Annotation);
                if (recover)
                {
                    File.Delete(order + ".part");
                    File.Delete(label + ".part");
                    if (!File.Exists(order) && !File.Exists(label)) continue;
                    if (!File.Exists(order) || !File.Exists(label))
                    {
                        var orphan = File.Exists(order) ? order : label;
                        File.Move(orphan, orphan + ".incomplete");
                        throw new InvalidDataException("Eksik dosya çifti.");
                    }
                    validator.Validate(order, label, book.Order, book.Cells);
                }
                else
                {
                    Publish(order, label, book, job.Settings.LabelFormat, token);
                }
                job.Entries.Add(entry);
                if (job.Settings.Preview)
                    job.PreviewSheets = SheetAnnotation.From(book.Cells);
                job.Record();
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
            {
                job.Record($"{plan.DocumentId} / {ex.Message}");
                if (ex is IOException or UnauthorizedAccessException) throw;
            }
        }
    }

    private void Publish(string order, string label, WorkbookPlan book, AnnotationFormat format, CancellationToken token)
    {
        string xlsx = order + ".part", tags = label + ".part";
        try
        {
            excel.Write(xlsx, book.Cells);
            token.ThrowIfCancellationRequested();
            annotations.Write(tags, book.Cells, format, Path.GetFileName(order));
            validator.Validate(xlsx, tags, book.Order, book.Cells);
            token.ThrowIfCancellationRequested();
            File.Move(xlsx, order);
            try { File.Move(tags, label); }
            catch
            {
                File.Delete(order);
                throw;
            }
        }
        finally
        {
            File.Delete(xlsx);
            File.Delete(tags);
        }
    }

    public void Recover(GenerationQueue queue, CancellationToken token)
    {
        if (!Directory.Exists(options.StateRoot)) return;
        foreach (var marker in Directory.EnumerateFiles(options.StateRoot, "*.pending"))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(marker), "D", out var id)) continue;
            try
            {
                PendingRun pending;
                using (var stream = File.OpenRead(marker))
                    pending = (PendingRun)Journal.Deserialize(stream)!;
                System.ComponentModel.DataAnnotations.Validator.ValidateObject(pending.Settings, new(pending.Settings), true);
                string root = folders.Validate(pending.Directory);
                folders.CheckDestinations(root);
                var job = new GenerationJob(pending.Settings, root, id);
                job.Begin(root);
                Process(job, true, token, legacyFlatLayout: !pending.SplitFolders);
                job.Finish("Interrupted");
                queue.Restore(job);
                File.Delete(marker);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Yarım kalan iş doğrulanamadı: {Id}", id);
            }
        }
    }
}

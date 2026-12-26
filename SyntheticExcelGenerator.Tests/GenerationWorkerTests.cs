using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;
using SyntheticExcelGenerator.Templates;
using Xunit.Abstractions;

namespace SyntheticExcelGenerator.Tests;

public class GenerationWorkerTests(ITestOutputHelper output) : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory();
    private readonly GenerationQueue queue = new();

    private string Output => Directory.CreateDirectory(Path.Combine(root.FullName, "Output")).FullName;
    private string State => Path.Combine(root.FullName, "State");
    private OutputFolders Folders => new(Path.Combine(root.FullName, "wwwroot"));
    private static WorkbookPlanner Workbooks => new(new(), new(), new(), new(),
        [new StandardTemplate(), new VerticalTemplate(), new IrregularTemplate(), new MultiTableTemplate()]);

    private DatasetGenerator CreateGenerator() => new(new DatasetOptions(State, 10000), Folders, new(),
        Workbooks, new(), new(), new(), NullLogger<DatasetGenerator>.Instance);

    public void Dispose() => root.Delete(true);

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        while (!condition()) await Task.Delay(10, timeout.Token);
    }

    [Theory]
    [InlineData(AnnotationFormat.Excel)]
    [InlineData(AnnotationFormat.Json)]
    public async Task SingleWorkerValidatesOneHundredDocuments(AnnotationFormat format)
    {
        using var worker = new GenerationWorker(queue, CreateGenerator(), NullLogger<GenerationWorker>.Instance);
        await worker.StartAsync(default);
        var watch = Stopwatch.StartNew();
        var job = queue.TryStart(new GeneratorSettings { Count = 100, LabelFormat = format }, Output)!;
        await WaitUntil(() => !job.Status.Active);
        watch.Stop();
        await worker.StopAsync(default);
        var status = job.Status;
        Assert.True(status.State == "Completed", status.Error);
        Assert.Equal(100, status.Completed);
        Assert.Equal(0, status.Failed);
        var directory = status.Directory!;
        Assert.Equal(2, Directory.GetDirectories(directory).Length);
        foreach (var name in new[] { "Exceller", "Etiketler" })
        {
            var parent = Path.Combine(directory, name);
            Assert.Empty(Directory.GetFiles(parent));
            Assert.Equal(3, Directory.GetDirectories(parent).Length);
            Assert.Equal(80, Directory.GetFiles(Path.Combine(parent, "train")).Length);
            Assert.Equal(10, Directory.GetFiles(Path.Combine(parent, "val")).Length);
            Assert.Equal(10, Directory.GetFiles(Path.Combine(parent, "test")).Length);
        }
        Assert.Equal(200, Directory.GetFiles(directory, "*", SearchOption.AllDirectories).Length);
        Assert.Equal(format == AnnotationFormat.Excel ? 0 : 100, Directory.GetFiles(directory, "*.json*", SearchOption.AllDirectories).Length);
        Assert.Equal(100, job.Entries.Count);
        Assert.Equal(4, job.Entries.DistinctBy(f => f.TemplateFamily.Split('-')[0]).Count());
        Assert.All(job.Entries, entry =>
        {
            Assert.True(entry.Validated);
            var split = entry.Split == "validation" ? "val" : entry.Split;
            Assert.StartsWith($"Exceller/{split}/", entry.Excel);
            Assert.StartsWith($"Etiketler/{split}/", entry.Annotation);
            Assert.Equal(Path.GetFileNameWithoutExtension(entry.Excel), Path.GetFileNameWithoutExtension(entry.Annotation));
            Assert.EndsWith(format == AnnotationFormat.Json ? ".json" : ".xlsx", entry.Annotation);
            Assert.True(File.Exists(Path.Combine(directory, entry.Excel)));
            Assert.True(File.Exists(Path.Combine(directory, entry.Annotation)));
        });
        Assert.All(job.Entries.GroupBy(x => x.CustomerId), g => Assert.Single(g.Select(x => x.Split).Distinct()));
        Assert.All(job.Entries.GroupBy(x => x.TemplateFamily), g => Assert.Single(g.Select(x => x.Split).Distinct()));
        var bytes = root.EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        output.WriteLine($"100 pairs: {watch.Elapsed.TotalSeconds:F2} seconds, {bytes} bytes");
    }

    [Fact]
    public async Task CancelPreservesOnlyCompletedPairsAndAllowsNewJob()
    {
        var settings = new GeneratorSettings { Count = 200, StockCount = 12 };
        var job = queue.TryStart(settings, Output)!;
        Assert.Null(queue.TryStart(settings, Output));
        using var worker = new GenerationWorker(queue, CreateGenerator(), NullLogger<GenerationWorker>.Instance);
        await worker.StartAsync(default);
        await WaitUntil(() => job.Status.Completed > 0 || !job.Status.Active);
        job.Cancel();
        await WaitUntil(() => !job.Status.Active);
        var status = job.Status;
        Assert.Equal("Cancelled", status.State);
        Assert.Equal(status.Completed, job.Entries.Count);
        Assert.Empty(Directory.GetFiles(Output, "*.part", SearchOption.AllDirectories));
        Assert.Equal(status.Completed * 2, Directory.GetFiles(status.Directory!, "*", SearchOption.AllDirectories).Length);
        var next = queue.TryStart(settings with { Preview = true }, Output)!;
        await WaitUntil(() => !next.Status.Active);
        Assert.Equal(1, next.Status.Completed);
        Assert.StartsWith("Exceller/preview_", Assert.Single(next.Entries).Excel);
        await worker.StopAsync(default);
    }

    [Fact]
    public async Task UnwritableRootCannotCountSuccess()
    {
        string file = Path.Combine(root.FullName, "blocked");
        File.WriteAllText(file, "blocked");
        using var worker = new GenerationWorker(queue, CreateGenerator(), NullLogger<GenerationWorker>.Instance);
        await worker.StartAsync(default);
        var job = queue.TryStart(new GeneratorSettings { Preview = true }, file)!;
        await WaitUntil(() => !job.Status.Active);
        Assert.Equal("Failed", job.Status.State);
        Assert.Equal(0, job.Status.Completed);
        await worker.StopAsync(default);
    }

    [Fact]
    public void RestartExcludesBrokenPairs()
    {
        var generator = CreateGenerator();
        var job = new GenerationJob(new GeneratorSettings { Count = 2, StockCount = 12, MaxItems = 2 }, Output);
        Assert.Equal("Completed", generator.Run(job, default));
        File.Delete(Path.Combine(Output, job.Entries[0].Annotation));
        var marker = Path.Combine(State, $"{job.Status.Id:D}.pending");
        using (var stream = File.Create(marker))
            new System.Xml.Serialization.XmlSerializer(typeof(PendingRun))
                .Serialize(stream, new PendingRun { Directory = Output, Settings = job.Settings, SplitFolders = true });
        generator.Recover(queue, default);
        var result = queue.Latest!;
        Assert.Equal("Interrupted", result.Status.State);
        Assert.Equal(job.Entries[1], Assert.Single(result.Entries));
        Assert.Equal(1, result.Status.Failed);
    }

    [Theory]
    [InlineData(AnnotationFormat.Excel)]
    [InlineData(AnnotationFormat.Json)]
    public void EstimationWritesNothingAndIncludesBothFiles(AnnotationFormat format)
    {
        var settings = new GeneratorSettings { Preview = true, LabelFormat = format, StockCount = 10, MinItems = 2, MaxItems = 2 };
        var estimator = new SizeEstimator(new(), Workbooks, new(), new(), Folders);
        var estimate = estimator.Estimate(settings, Output, default);
        Assert.Empty(Directory.GetFileSystemEntries(Output));
        Assert.True(estimate.OrderBytes > 0 && estimate.LabelBytes > 0);
        Assert.True(estimate.RequiredBytes > estimate.EstimatedBytes);
        var job = new GenerationJob(settings, Output);
        Assert.Equal("Completed", CreateGenerator().Run(job, default));
        var actual = new DirectoryInfo(Output).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        Assert.InRange(actual, estimate.EstimatedBytes - 256, estimate.EstimatedBytes + 256);
        var report = new WorkbookReport(new(), new(), new());
        Assert.NotEmpty(report.Catalog(settings));
        Assert.NotEmpty(report.Create(job));
    }

    [Fact]
    public void EmptySplitsAreCreatedAndExistingFilesArePreserved()
    {
        var settings = new GeneratorSettings { Count = 1, Train = 0, Validation = 100, Test = 0,
            StockCount = 10, MaxItems = 2 };
        var generator = CreateGenerator();
        for (int i = 0; i < 2; i++)
            Assert.Equal("Completed", generator.Run(new GenerationJob(settings, Output), default));
        foreach (string parent in new[] { "Exceller", "Etiketler" })
        {
            Assert.Empty(Directory.GetFiles(Path.Combine(Output, parent, "train")));
            Assert.Empty(Directory.GetFiles(Path.Combine(Output, parent, "test")));
            Assert.Equal(2, Directory.GetFiles(Path.Combine(Output, parent, "val")).Length);
        }
    }

    [Fact]
    public void SplitNameCollisionIsDetectedBeforeCreatingFolders()
    {
        var parent = Directory.CreateDirectory(Path.Combine(Output, "Etiketler"));
        var conflict = Path.Combine(parent.FullName, "test");
        File.WriteAllText(conflict, "keep");
        Assert.Throws<ArgumentException>(() => Folders.CreateDestinations(Output));
        Assert.Equal("keep", File.ReadAllText(conflict));
        Assert.False(Directory.Exists(Path.Combine(Output, "Exceller")));
    }

    [Fact]
    public void SelectedDirectoryMustBeLocalAndOutsideWebRoot()
    {
        Assert.Throws<ArgumentException>(() => Folders.Validate(null));
        Assert.Throws<ArgumentException>(() => Folders.Validate("relative"));
        var web = Directory.CreateDirectory(Path.Combine(root.FullName, "wwwroot", "files"));
        Assert.Throws<ArgumentException>(() => Folders.Validate(web.FullName));
        Assert.Equal(Output, Folders.Validate(Output));
        Assert.Contains(Folders.List(root.FullName).Folders, f => f.Path == Output);
        File.WriteAllText(Path.Combine(Output, "Etiketler"), "keep");
        Assert.Throws<ArgumentException>(() => Folders.CheckDestinations(Output));
    }

    [Fact]
    public void StartRequiresConfirmationAndUsesTheEstimatedSettings()
    {
        using var cache = new Microsoft.Extensions.Caching.Memory.MemoryCache(
            new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions());
        var estimator = new SizeEstimator(new(), Workbooks, new(), new(), Folders);
        var controller = new SyntheticExcelGenerator.Controllers.GeneratorController(
            queue, new DatasetOptions(State, 10000), Folders, estimator, cache, new(new(), new(), new()));
        var settings = new GeneratorSettings { StockCount = 10, Count = 2, MinItems = 2, MaxItems = 2 };
        Assert.IsType<BadRequestObjectResult>(controller.Estimate(settings, null, default));
        var result = Assert.IsType<OkObjectResult>(controller.Estimate(settings, Output, default));
        var ticket = System.Text.Json.JsonSerializer.SerializeToElement(result.Value).GetProperty("ticket").GetGuid();
        Assert.IsType<BadRequestObjectResult>(controller.Start(ticket, false));
        Assert.IsType<BadRequestObjectResult>(controller.Start(Guid.NewGuid(), true));
        Assert.Null(queue.Latest);
        Assert.Empty(Directory.GetFileSystemEntries(Output));
        Assert.IsType<AcceptedResult>(controller.Start(ticket, true));
        Assert.Equal(Output, queue.Latest!.OutputDirectory);
        Assert.Equal(settings, queue.Latest.Settings);
        Assert.IsType<ConflictObjectResult>(controller.Start(ticket, true));
        queue.Latest.Finish("Cancelled");
        Assert.IsType<BadRequestObjectResult>(controller.Start(ticket, true));
    }
}

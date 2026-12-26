using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using SyntheticExcelGenerator.Models;
using SyntheticExcelGenerator.Services;

namespace SyntheticExcelGenerator.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class GeneratorController(GenerationQueue queue, DatasetOptions options, OutputFolders folders,
    SizeEstimator estimator, IMemoryCache cache, WorkbookReport reports) : Controller
{
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private sealed record EstimateTicket(GeneratorSettings Settings, string Directory, long RequiredBytes);

    [HttpGet]
    public IActionResult Index()
    {
        var job = queue.Latest;
        ViewData["JobId"] = job?.Status.Id;
        ViewData["Limit"] = options.MaxDocuments;
        ViewData["Directory"] = job?.Status.Active == true ? job.OutputDirectory : null;
        return View(job?.Settings ?? new GeneratorSettings { Count = options.MaxDocuments });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Folders([FromForm] string? path)
        => WithFolderAccess(() => Ok(folders.List(path)));

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Estimate([FromForm] GeneratorSettings settings, [FromForm] string? directory,
        CancellationToken token)
    {
        if (!ModelState.IsValid)
        {
            var error = ModelState[string.Empty]?.Errors.FirstOrDefault()?.ErrorMessage;
            return BadRequest(new { error = error ?? "Alanları ve izin verilen sayı aralıklarını kontrol edin." });
        }
        if (settings.Target > options.MaxDocuments)
            return BadRequest(new { error = $"En fazla {options.MaxDocuments} belge oluşturabilirsiniz." });
        if (queue.Latest?.Status.Active == true) return Busy();
        return WithFolderAccess(() =>
        {
            string path = folders.Validate(directory);
            folders.CheckDestinations(path);
            var estimate = estimator.Estimate(settings, path, token);
            Guid? ticket = null;
            if (estimate.EnoughSpace)
            {
                ticket = Guid.NewGuid();
                cache.Set(ticket.Value, new EstimateTicket(settings, path, estimate.RequiredBytes), TimeSpan.FromMinutes(10));
            }
            return Ok(new { ticket, directory = path, count = settings.Target, labelExtension = settings.LabelFormat == AnnotationFormat.Json ? ".json" : ".xlsx", estimate });
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Start([FromForm] Guid ticket, [FromForm] bool confirmed)
    {
        if (queue.Latest?.Status.Active == true) return Busy();
        if (!confirmed || !cache.TryGetValue<EstimateTicket>(ticket, out var request) || request == null)
            return BadRequest(new { error = "Boyut tahminini yeniden alın ve üretimi onaylayın." });
        return WithFolderAccess(() =>
        {
            var directory = folders.Validate(request.Directory);
            folders.CheckDestinations(directory);
            if (folders.Available(directory) < request.RequiredBytes)
                return BadRequest(new { error = "Seçilen sürücüde yeterli boş alan kalmadı." });
            var job = queue.TryStart(request.Settings, directory);
            if (job == null) return Busy();
            cache.Remove(ticket);
            return Accepted(new { jobId = job.Status.Id });
        });
    }

    private IActionResult WithFolderAccess(Func<IActionResult> action)
    {
        try { return action(); }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return BadRequest(new { error = "Klasöre erişilemedi. Yolu ve klasör izinlerini kontrol edin." });
        }
    }

    private IActionResult Busy() => Conflict(new { error = "Başka bir üretim sürüyor.", jobId = queue.Latest?.Status.Id });

    [HttpGet]
    public IActionResult Status(Guid id)
        => queue.Find(id) is { } job ? Ok(job.Status) : NotFound();

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(Guid id)
    {
        var job = queue.Find(id);
        if (job == null) return NotFound();
        job.Cancel();
        return Accepted(job.Status);
    }

    [HttpGet]
    public IActionResult Preview(Guid id)
    {
        var job = queue.Find(id);
        return job is { Status.Active: false, PreviewSheets: not null }
            ? Ok(new { sheets = job.PreviewSheets }) : NotFound();
    }

    [HttpGet]
    public IActionResult Download(Guid id, string kind)
    {
        var job = queue.Find(id);
        if (job == null || job.Status.Active) return NotFound();
        if (kind == "manifest") return File(reports.Create(job), ExcelType, "UretimKaydi.xlsx");
        if (kind == "erp") return File(reports.Catalog(job.Settings), ExcelType, "Katalog.xlsx");
        if (!job.Settings.Preview || job.Entries.Count != 1) return NotFound();
        var entry = job.Entries[0];
        var relative = kind switch { "excel" => entry.Excel, "labels" => entry.Annotation, _ => null };
        if (relative == null) return NotFound();
        var file = Path.Combine(job.OutputDirectory, relative);
        if (!System.IO.File.Exists(file) || new FileInfo(file).LinkTarget != null ||
            new DirectoryInfo(Path.GetDirectoryName(file)!).LinkTarget != null) return NotFound();
        return PhysicalFile(file, file.EndsWith(".json") ? "application/json" : ExcelType, Path.GetFileName(file));
    }
}

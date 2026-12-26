namespace SyntheticExcelGenerator.Models;

public sealed record JobStatus(Guid Id, string State, int Target, int Completed, int Failed, bool Preview,
    DateTimeOffset CreatedAt, DateTimeOffset? StartedAt = null, DateTimeOffset? FinishedAt = null,
    string? Error = null, string? Directory = null)
{
    public bool Active => FinishedAt == null;
    public int Remaining => Target - Completed - Failed;
}

public sealed class GenerationJob(GeneratorSettings settings, string outputDirectory, Guid? restoredId = null)
{
    private readonly Lock gate = new();
    private readonly CancellationTokenSource cancellation = new();
    private JobStatus status = new(restoredId ?? Guid.NewGuid(), "Queued", settings.Target, 0, 0, settings.Preview, DateTimeOffset.UtcNow);

    public string OutputDirectory { get; } = outputDirectory;
    public List<ManifestEntry> Entries { get; } = [];
    public List<string> Errors { get; } = [];
    public SheetAnnotation[]? PreviewSheets { get; set; }
    public GeneratorSettings Settings { get; } = settings;
    public CancellationToken Token => cancellation.Token;
    public JobStatus Status { get { lock (gate) return status; } }

    public void Cancel()
    {
        lock (gate)
        {
            if (!status.Active) return;
            status = status with { State = "Cancelling" };
            cancellation.Cancel();
        }
    }

    public void Begin(string directory)
    {
        lock (gate) status = status with { StartedAt = DateTimeOffset.UtcNow, Directory = directory,
            State = cancellation.IsCancellationRequested ? "Cancelling" : "Running" };
    }

    public void Record(string? error = null)
    {
        if (error != null) Errors.Add(error);
        lock (gate) status = error == null ? status with { Completed = status.Completed + 1 }
            : status with { Failed = status.Failed + 1, Error = error };
    }

    public void Finish(string state, string? error = null)
    {
        lock (gate) status = status with { State = state, Error = error ?? status.Error, FinishedAt = DateTimeOffset.UtcNow };
    }
}

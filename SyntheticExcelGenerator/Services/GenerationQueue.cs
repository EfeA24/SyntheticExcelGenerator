using System.Threading.Channels;
using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed class GenerationQueue
{
    private readonly Channel<GenerationJob> channel = Channel.CreateUnbounded<GenerationJob>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly Dictionary<Guid, GenerationJob> jobs = [];
    private readonly Lock gate = new();
    private GenerationJob? latest;
    public GenerationJob? Latest { get { lock (gate) return latest; } }
    public GenerationJob? Find(Guid id) { lock (gate) return jobs.GetValueOrDefault(id); }

    public GenerationJob? TryStart(GeneratorSettings settings, string directory)
    {
        lock (gate)
        {
            if (latest?.Status.Active == true) return null;
            var job = new GenerationJob(settings, directory);
            jobs.Add(job.Status.Id, job);
            latest = job;
            channel.Writer.TryWrite(job);
            return job;
        }
    }

    public void Restore(GenerationJob job)
    {
        lock (gate)
        {
            jobs[job.Status.Id] = job;
            if (latest?.Status.Active != true) latest = job;
        }
    }

    public ValueTask<GenerationJob> ReadAsync(CancellationToken token) => channel.Reader.ReadAsync(token);
}

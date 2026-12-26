namespace SyntheticExcelGenerator.Services;

public sealed class GenerationWorker(GenerationQueue queue, DatasetGenerator generator,
    ILogger<GenerationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        generator.Recover(queue, stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            var job = await queue.ReadAsync(stoppingToken);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(job.Token, stoppingToken);
            try
            {
                job.Finish(generator.Run(job, cancellation.Token));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                job.Finish("Cancelled");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Üretim durdu. İş {Id}", job.Status.Id);
                job.Finish("Failed", ex.Message);
            }
        }
    }
}

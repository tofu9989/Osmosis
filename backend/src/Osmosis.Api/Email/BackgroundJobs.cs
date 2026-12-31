using System.Threading.Channels;

namespace Osmosis.Api.Email;

/// <summary>
/// Runs work after the response is sent. Jobs live in memory, so one that is waiting when the API stops is lost.
/// </summary>
public class BackgroundJobs(IServiceScopeFactory scopes, ILogger<BackgroundJobs> logger) : BackgroundService
{
    private readonly Channel<Func<IServiceProvider, CancellationToken, Task>> queue =
        Channel.CreateUnbounded<Func<IServiceProvider, CancellationToken, Task>>();

    public void Enqueue(Func<IServiceProvider, CancellationToken, Task> job) => queue.Writer.TryWrite(job);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await job(scope.ServiceProvider, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "A background job failed");
            }
        }
    }
}

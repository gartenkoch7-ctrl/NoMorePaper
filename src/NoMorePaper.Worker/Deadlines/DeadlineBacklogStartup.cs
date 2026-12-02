using NoMorePaper.Application.Deadlines;

namespace NoMorePaper.Worker.Deadlines;

/// <summary>
/// Once per Worker start: queues the deadline stage for the documents of the last 12 months that were never
/// looked at for deadlines (<see cref="EnqueueDeadlineBacklog"/>, ADR-0028, F7). Retried until it succeeds,
/// because the database may start later than the Worker; documents are processed meanwhile.
/// </summary>
internal sealed class DeadlineBacklogStartup(IServiceScopeFactory scopes, TimeProvider time, ILogger<DeadlineBacklogStartup> logger) : BackgroundService
{
    /// <summary>Waits between tries: 30 s at first, doubled up to 10 min.</summary>
    public static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = FirstDelay;
        while (true)
        {
            try
            {
                var scope = scopes.CreateAsyncScope();
                await using (scope.ConfigureAwait(false))
                {
                    var count = await scope.ServiceProvider.GetRequiredService<EnqueueDeadlineBacklog>().RunAsync(stoppingToken).ConfigureAwait(false);
                    logger.DeadlineBacklogQueued(count);
                    return;
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.DeadlineBacklogNotQueued(exception.GetType().Name, (int)delay.TotalSeconds);
            }

            await Task.Delay(delay, time, stoppingToken).ConfigureAwait(false);
            delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxDelay.Ticks));
        }
    }
}

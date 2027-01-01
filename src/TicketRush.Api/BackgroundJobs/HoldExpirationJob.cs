using TicketRush.Application.Holds;
using Microsoft.Extensions.Options;

namespace TicketRush.Api.BackgroundJobs;

public sealed class HoldExpirationJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeSpan _interval;
    private readonly ILogger<HoldExpirationJob> _logger;

    public HoldExpirationJob(IServiceScopeFactory scopeFactory, IOptions<HoldOptions> options, ILogger<HoldExpirationJob> logger)
    {
        _scopeFactory = scopeFactory;
        _interval = options.Value.ExpirationInterval;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunTourAsync(stoppingToken);
        }
    }

    private async Task RunTourAsync(CancellationToken stoppingToken)
    {
        try
        {
            int expired;
            do
            {
                // A fresh scope (and DbContext) per batch: nothing tracked survives into the next one.
                await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<HoldExpirationService>();

                expired = await service.ExpireDueHoldsAsync(stoppingToken);
                if (expired > 0)
                {
                    _logger.LogInformation("Expired {Count} hold(s).", expired);
                }
            }
            // A full batch means more are probably waiting: drain now instead of waiting for the next tick.
            while (expired == HoldExpirationService.BatchSize && !stoppingToken.IsCancellationRequested);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down: the transaction rolled back, the next instance will pick these holds up.
        }
        catch (Exception ex)
        {
            // Never let one failed tour stop the host (StopHost would take the whole API down).
            _logger.LogError(ex, "Hold expiration tour failed; will retry on the next tick.");
        }
    }
}

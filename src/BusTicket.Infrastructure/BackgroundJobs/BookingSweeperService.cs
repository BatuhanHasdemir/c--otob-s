using BusTicket.Application.Bookings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BusTicket.Infrastructure.BackgroundJobs;

/// <summary>Runs <see cref="IBookingSweeper"/> every interval (PLAN.md §6.1-g: 30 s, threshold 2 min).</summary>
public sealed class BookingSweeperService(
    IServiceScopeFactory scopeFactory,
    IOptions<BookingSweeperOptions> options,
    ILogger<BookingSweeperService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("Booking sweeper is disabled");
            return;
        }

        using var timer = new PeriodicTimer(options.Value.Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IBookingSweeper>().SweepOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // One failed round must not stop the safety net; the next tick tries again.
                logger.LogError(exception, "Booking sweeper round failed");
            }
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ConnectingPurchaseRecovery>().SweepOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Connecting purchase recovery round failed");
            }
        }
    }
}

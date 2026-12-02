
using DisasterWatch.Api.Services.Interfaces;

namespace DisasterWatch.Api.BackgroundServices;

public class GdacsBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<GdacsBackgroundService> _logger;

    public GdacsBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<GdacsBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "GDACS background service started.");

        // Import immediately when the application starts.
        await ImportDisastersAsync(stoppingToken);

        using var timer = new PeriodicTimer(
            TimeSpan.FromMinutes(30));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await ImportDisastersAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Expected when the application shuts down.
        }

        _logger.LogInformation(
            "GDACS background service stopped.");
    }

    private async Task ImportDisastersAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();

            var gdacsService =
                scope.ServiceProvider
                    .GetRequiredService<IGdacsDisasterService>();

            var eventService =
                scope.ServiceProvider
                    .GetRequiredService<IDisasterEventService>();

            var alertService =
                scope.ServiceProvider
                    .GetRequiredService<IAlertService>();

            var disasters =
                await gdacsService.GetRecentDisastersAsync(
                    cancellationToken);

            var importedCount =
                await eventService.ImportEventsAsync(disasters);

            var alertsGenerated =
                await alertService.GenerateAlertsAsync();

            _logger.LogInformation(
                "GDACS import completed. Fetched: {Fetched}, Imported: {Imported}, Alerts: {Alerts}",
                disasters.Count,
                importedCount,
                alertsGenerated);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Expected during application shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "An error occurred during GDACS background import.");
        }
    }
}

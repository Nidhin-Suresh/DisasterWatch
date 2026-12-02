
using DisasterWatch.Api.Services.Interfaces;

namespace DisasterWatch.Api.BackgroundServices;

public class NasaEonetBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NasaEonetBackgroundService> _logger;

    public NasaEonetBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<NasaEonetBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "NASA EONET background service started.");

        using var timer = new PeriodicTimer(
            TimeSpan.FromMinutes(30));

        // Run once immediately when the application starts.
        await ImportEventsAsync(stoppingToken);

        // Then run every 30 minutes.
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await ImportEventsAsync(stoppingToken);
        }
    }

    private async Task ImportEventsAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();

            var nasaService = scope.ServiceProvider
                .GetRequiredService<INasaEonetService>();

            var eventService = scope.ServiceProvider
                .GetRequiredService<IDisasterEventService>();

            var alertService = scope.ServiceProvider
                .GetRequiredService<IAlertService>();

            var events = await nasaService.GetRecentDisastersAsync(
                cancellationToken);

            var importedCount =
                await eventService.ImportEventsAsync(events);

            var alertsGenerated =
                await alertService.GenerateAlertsAsync();

            _logger.LogInformation(
                "NASA EONET import completed. Fetched: {Fetched}, Imported: {Imported}, Alerts: {Alerts}",
                events.Count,
                importedCount,
                alertsGenerated);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Application is shutting down.
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "NASA EONET background import failed.");
        }
    }
}

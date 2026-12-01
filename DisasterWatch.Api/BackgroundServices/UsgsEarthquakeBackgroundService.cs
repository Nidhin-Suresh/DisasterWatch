
using DisasterWatch.Api.Services.Interfaces;

namespace DisasterWatch.Api.BackgroundServices;

public class UsgsEarthquakeBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<UsgsEarthquakeBackgroundService> _logger;

    public UsgsEarthquakeBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<UsgsEarthquakeBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "USGS earthquake background service started.");

        using var timer = new PeriodicTimer(
            TimeSpan.FromMinutes(15));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();

                var usgsService = scope.ServiceProvider
                    .GetRequiredService<IUsgsEarthquakeService>();

                var eventService = scope.ServiceProvider
                    .GetRequiredService<IDisasterEventService>();

                var alertService = scope.ServiceProvider
                    .GetRequiredService<IAlertService>();

                var earthquakes = await usgsService
                    .GetRecentEarthquakesAsync(stoppingToken);

                var importedCount = await eventService
                    .ImportEventsAsync(earthquakes);

                var alertsGenerated = await alertService
                    .GenerateAlertsAsync();

                _logger.LogInformation(
                    "USGS fetched {FetchedCount} earthquakes. " +
                    "Imported {ImportedCount} new events. " +
                    "Generated {AlertsGenerated} alerts.",
                    earthquakes.Count,
                    importedCount,
                    alertsGenerated);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error while importing USGS earthquake data.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation(
            "USGS earthquake background service stopped.");
    }
}

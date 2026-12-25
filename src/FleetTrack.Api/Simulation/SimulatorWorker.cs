using FleetTrack.Api.Data;

namespace FleetTrack.Api.Simulation;

/// <summary>Background task that sends a simulated reading for every machine every few seconds.</summary>
public class SimulatorWorker(
    MachineRepository machines,
    TelemetryRepository telemetry,
    IConfiguration configuration,
    ILogger<SimulatorWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var simulator = new SensorSimulator(Random.Shared);
        var seconds = Math.Max(1, configuration.GetValue("Simulator:IntervalSeconds", 3));
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    foreach (var machine in await machines.GetAllAsync())
                        await telemetry.AddReadingAsync(machine.Id, simulator.Next(machine));
                }
                catch (Exception ex)
                {
                    // A short database outage must not stop the simulator forever.
                    logger.LogError(ex, "Could not save simulated readings");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The application is shutting down.
        }
    }
}

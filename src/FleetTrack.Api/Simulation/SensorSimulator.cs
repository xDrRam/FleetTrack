using FleetTrack.Api.Domain;
using FleetTrack.Api.Endpoints;

namespace FleetTrack.Api.Simulation;

/// <summary>Produces the next sensor values from the previous ones. Same seed, same results.</summary>
public class SensorSimulator(Random random)
{
    private const double NormalTemp = 90;

    public CreateReadingRequest Next(MachineSummary machine)
    {
        var fuel = (double)(machine.FuelPercent ?? 80);
        var temp = (double)(machine.CoolantTempC ?? (decimal)NormalTemp);

        // Fuel goes down while working. Near empty, the operator fills the tank.
        fuel = fuel < 8 ? 100 : fuel - Between(0.3, 1.5);

        // Temperature drifts back to normal, with noise and an occasional overheating spike.
        temp += (NormalTemp - temp) * 0.2 + Between(-2, 2);
        if (random.NextDouble() < 0.02) temp += Between(15, 25);

        return new CreateReadingRequest(
            machine.EngineHours + Round(Between(0.05, 0.25)),
            Round(Math.Clamp(fuel, 0, 100)),
            Round(Math.Clamp(temp, 0, 130)));
    }

    private double Between(double min, double max) => min + random.NextDouble() * (max - min);

    private static decimal Round(double value) => Math.Round((decimal)value, 2);
}

using FleetTrack.Api.Domain;
using FleetTrack.Api.Simulation;

namespace FleetTrack.Tests;

public class SensorSimulatorTests
{
    [Fact]
    public void Long_run_keeps_values_realistic_and_reaches_the_alert_limits()
    {
        var simulator = new SensorSimulator(new Random(42));
        var machine = new MachineSummary { EngineHours = 100 };
        var sawLowFuel = false;
        var sawOverheating = false;

        for (var i = 0; i < 5_000; i++)
        {
            var next = simulator.Next(machine);

            Assert.True(next.EngineHours > machine.EngineHours);
            Assert.InRange(next.FuelPercent, 0, 100);
            Assert.InRange(next.CoolantTempC, 0, 130);
            sawLowFuel |= next.FuelPercent < AlertRules.LowFuelOpensBelow;
            sawOverheating |= next.CoolantTempC > AlertRules.HighTempOpensAbove;

            machine = new MachineSummary
            {
                EngineHours = next.EngineHours,
                FuelPercent = next.FuelPercent,
                CoolantTempC = next.CoolantTempC
            };
        }

        Assert.True(sawLowFuel);
        Assert.True(sawOverheating);
    }
}

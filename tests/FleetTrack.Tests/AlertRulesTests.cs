using FleetTrack.Api.Domain;

namespace FleetTrack.Tests;

public class AlertRulesTests
{
    private static readonly HashSet<AlertType> NoAlerts = [];

    [Fact]
    public void Normal_values_change_nothing()
    {
        var changes = AlertRules.Evaluate(60, 90, 100, NoAlerts);

        Assert.Empty(changes.ToOpen);
        Assert.Empty(changes.ToResolve);
    }

    [Theory]
    [InlineData(14.9, 90, 100, AlertType.LowFuel)]
    [InlineData(60, 105.1, 100, AlertType.HighTemperature)]
    [InlineData(60, 90, 0, AlertType.ServiceDue)]
    public void Value_past_its_limit_opens_an_alert(
        double fuel, double temp, double hoursLeft, AlertType expected)
    {
        var changes = AlertRules.Evaluate((decimal)fuel, (decimal)temp, (decimal)hoursLeft, NoAlerts);

        Assert.Equal(expected, Assert.Single(changes.ToOpen).Type);
    }

    [Fact]
    public void Values_exactly_on_the_limit_do_not_open_alerts()
    {
        Assert.Empty(AlertRules.Evaluate(15, 105, 1, NoAlerts).ToOpen);
    }

    [Fact]
    public void Open_alert_is_not_opened_twice()
    {
        Assert.Empty(AlertRules.Evaluate(5, 90, 100, new HashSet<AlertType> { AlertType.LowFuel }).ToOpen);
    }

    [Theory]
    [InlineData(20, false)] // Above the open limit, but not yet refueled.
    [InlineData(25, true)]
    public void Low_fuel_resolves_only_after_refueling(double fuel, bool resolves)
    {
        var changes = AlertRules.Evaluate((decimal)fuel, 90, 100, new HashSet<AlertType> { AlertType.LowFuel });

        Assert.Equal(resolves, changes.ToResolve.Contains(AlertType.LowFuel));
    }
}

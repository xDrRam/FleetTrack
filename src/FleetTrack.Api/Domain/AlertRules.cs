using System.Globalization;

namespace FleetTrack.Api.Domain;

public record AlertChanges(
    IReadOnlyList<(AlertType Type, string Message)> ToOpen,
    IReadOnlyList<AlertType> ToResolve);

/// <summary>
/// Decides which alerts to open or resolve. It has no database access, so it is easy to test.
/// </summary>
public static class AlertRules
{
    // The resolve limit differs from the open limit on purpose. With a single limit, a sensor
    // moving between 14.9% and 15.1% would open and close the same alert again and again.
    public const decimal LowFuelOpensBelow = 15;
    public const decimal LowFuelResolvesAt = 25;
    public const decimal HighTempOpensAbove = 105;
    public const decimal HighTempResolvesAt = 98;

    public static AlertChanges Evaluate(
        decimal fuelPercent,
        decimal coolantTempC,
        decimal hoursUntilService,
        IReadOnlySet<AlertType> openAlerts)
    {
        var toOpen = new List<(AlertType, string)>();
        var toResolve = new List<AlertType>();

        Check(AlertType.LowFuel,
            fuelPercent < LowFuelOpensBelow,
            fuelPercent >= LowFuelResolvesAt,
            Text($"Fuel at {fuelPercent:0.#}%"));

        Check(AlertType.HighTemperature,
            coolantTempC > HighTempOpensAbove,
            coolantTempC <= HighTempResolvesAt,
            Text($"Coolant at {coolantTempC:0.#} °C"));

        Check(AlertType.ServiceDue,
            hoursUntilService <= 0,
            hoursUntilService > 0,
            "Scheduled service is due");

        return new AlertChanges(toOpen, toResolve);

        void Check(AlertType type, bool shouldOpen, bool shouldResolve, string message)
        {
            var isOpen = openAlerts.Contains(type);
            if (!isOpen && shouldOpen) toOpen.Add((type, message));
            if (isOpen && shouldResolve) toResolve.Add(type);
        }
    }

    // Always use a dot as decimal separator, whatever the server language is.
    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

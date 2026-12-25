namespace FleetTrack.Api.Domain;

public enum MachineType { Tractor, Harvester, Sprayer }

public enum AlertType { LowFuel, HighTemperature, ServiceDue }

public class Machine
{
    public int Id { get; init; }
    public string SerialNumber { get; init; } = "";
    public string Name { get; init; } = "";
    public MachineType Type { get; init; }
    public decimal EngineHours { get; init; }
    public decimal LastServiceHours { get; init; }
    public int ServiceIntervalHours { get; init; }

    public decimal HoursUntilService => LastServiceHours + ServiceIntervalHours - EngineHours;
}

/// <summary>A machine plus its most recent sensor values, as shown on the dashboard.</summary>
public class MachineSummary : Machine
{
    public decimal? FuelPercent { get; init; }
    public decimal? CoolantTempC { get; init; }
    public DateTime? LastReadingAt { get; init; }
    public int OpenAlerts { get; init; }
}

public class Reading
{
    public long Id { get; init; }
    public int MachineId { get; init; }
    public decimal EngineHours { get; init; }
    public decimal FuelPercent { get; init; }
    public decimal CoolantTempC { get; init; }
    public DateTime RecordedAt { get; init; }
}

public class Alert
{
    public long Id { get; init; }
    public int MachineId { get; init; }
    public string MachineName { get; init; } = "";
    public AlertType Type { get; init; }
    public string Message { get; init; } = "";
    public DateTime CreatedAt { get; init; }
    public DateTime? ResolvedAt { get; init; }
}

public class ServiceRecord
{
    public int Id { get; init; }
    public int MachineId { get; init; }
    public decimal EngineHours { get; init; }
    public string Notes { get; init; } = "";
    public DateTime PerformedAt { get; init; }
}

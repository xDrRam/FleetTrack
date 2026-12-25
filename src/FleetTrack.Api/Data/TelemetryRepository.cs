using Dapper;
using FleetTrack.Api.Domain;
using FleetTrack.Api.Endpoints;
using MySqlConnector;

namespace FleetTrack.Api.Data;

public enum SaveResult { Saved, MachineNotFound, EngineHoursWentBack }

/// <summary>Stores readings and services, and keeps the alerts up to date.</summary>
public class TelemetryRepository(MySqlDataSource dataSource)
{
    public async Task<SaveResult> AddReadingAsync(int machineId, CreateReadingRequest reading)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var machine = await LockMachineAsync(connection, transaction, machineId);
        if (machine is null) return SaveResult.MachineNotFound;
        if (reading.EngineHours < machine.EngineHours) return SaveResult.EngineHoursWentBack;

        var now = DateTime.UtcNow;
        await connection.ExecuteAsync("""
            INSERT INTO readings (machine_id, engine_hours, fuel_percent, coolant_temp_c, recorded_at)
            VALUES (@machineId, @EngineHours, @FuelPercent, @CoolantTempC, @now);
            UPDATE machines SET engine_hours = @EngineHours WHERE id = @machineId;
            """,
            new { machineId, reading.EngineHours, reading.FuelPercent, reading.CoolantTempC, now },
            transaction);

        var openAlerts = await connection.QueryAsync<string>(
            "SELECT type FROM alerts WHERE machine_id = @machineId AND resolved_at IS NULL",
            new { machineId }, transaction);

        var changes = AlertRules.Evaluate(
            reading.FuelPercent,
            reading.CoolantTempC,
            machine.LastServiceHours + machine.ServiceIntervalHours - reading.EngineHours,
            openAlerts.Select(Enum.Parse<AlertType>).ToHashSet());

        foreach (var (type, message) in changes.ToOpen)
        {
            await connection.ExecuteAsync("""
                INSERT INTO alerts (machine_id, type, message, created_at)
                VALUES (@machineId, @type, @message, @now)
                """,
                new { machineId, type = type.ToString(), message, now }, transaction);
        }

        foreach (var type in changes.ToResolve)
            await ResolveAlertAsync(connection, transaction, machineId, type, now);

        await transaction.CommitAsync();
        return SaveResult.Saved;
    }

    /// <summary>Logs a service at the current engine hours, which restarts the service interval.</summary>
    public async Task<SaveResult> AddServiceAsync(int machineId, string notes)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var machine = await LockMachineAsync(connection, transaction, machineId);
        if (machine is null) return SaveResult.MachineNotFound;

        var now = DateTime.UtcNow;
        await connection.ExecuteAsync("""
            INSERT INTO service_records (machine_id, engine_hours, notes, performed_at)
            VALUES (@machineId, @EngineHours, @notes, @now);
            UPDATE machines SET last_service_hours = engine_hours WHERE id = @machineId;
            """,
            new { machineId, machine.EngineHours, notes, now }, transaction);

        await ResolveAlertAsync(connection, transaction, machineId, AlertType.ServiceDue, now);
        await transaction.CommitAsync();
        return SaveResult.Saved;
    }

    /// <returns>The latest readings, oldest first, ready to draw as a chart.</returns>
    public async Task<List<Reading>> GetReadingsAsync(int machineId, int limit)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var readings = (await connection.QueryAsync<Reading>(
            "SELECT * FROM readings WHERE machine_id = @machineId ORDER BY id DESC LIMIT @limit",
            new { machineId, limit })).AsList();
        readings.Reverse();
        return readings;
    }

    public async Task<List<ServiceRecord>> GetServicesAsync(int machineId)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        return (await connection.QueryAsync<ServiceRecord>(
            "SELECT * FROM service_records WHERE machine_id = @machineId ORDER BY id DESC",
            new { machineId })).AsList();
    }

    public async Task<List<Alert>> GetAlertsAsync(bool onlyOpen)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        return (await connection.QueryAsync<Alert>("""
            SELECT a.*, m.name AS machine_name
            FROM alerts a
            JOIN machines m ON m.id = a.machine_id
            WHERE @onlyOpen = FALSE OR a.resolved_at IS NULL
            ORDER BY a.id DESC
            LIMIT 100
            """, new { onlyOpen })).AsList();
    }

    // FOR UPDATE makes other requests for the same machine wait. Without it, two readings
    // arriving together could both see "no open alert" and create a duplicate.
    private static Task<Machine?> LockMachineAsync(
        MySqlConnection connection, MySqlTransaction transaction, int machineId) =>
        connection.QuerySingleOrDefaultAsync<Machine>(
            "SELECT * FROM machines WHERE id = @machineId FOR UPDATE", new { machineId }, transaction);

    private static Task ResolveAlertAsync(
        MySqlConnection connection, MySqlTransaction transaction, int machineId, AlertType type, DateTime now) =>
        connection.ExecuteAsync("""
            UPDATE alerts SET resolved_at = @now
            WHERE machine_id = @machineId AND type = @type AND resolved_at IS NULL
            """,
            new { machineId, type = type.ToString(), now }, transaction);
}

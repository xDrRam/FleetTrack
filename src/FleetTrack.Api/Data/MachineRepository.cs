using Dapper;
using FleetTrack.Api.Domain;
using FleetTrack.Api.Endpoints;
using MySqlConnector;

namespace FleetTrack.Api.Data;

public class MachineRepository(MySqlDataSource dataSource)
{
    private const string SelectSummary = """
        SELECT m.*, r.fuel_percent, r.coolant_temp_c, r.recorded_at AS last_reading_at,
               (SELECT COUNT(*) FROM alerts a
                WHERE a.machine_id = m.id AND a.resolved_at IS NULL) AS open_alerts
        FROM machines m
        LEFT JOIN readings r
               ON r.id = (SELECT MAX(id) FROM readings WHERE machine_id = m.id)
        """;

    public async Task<List<MachineSummary>> GetAllAsync()
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        return (await connection.QueryAsync<MachineSummary>($"{SelectSummary} ORDER BY m.name")).AsList();
    }

    public async Task<MachineSummary?> GetAsync(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<MachineSummary>(
            $"{SelectSummary} WHERE m.id = @id", new { id });
    }

    /// <returns>The new id, or null when the serial number already exists.</returns>
    public async Task<int?> CreateAsync(CreateMachineRequest request)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        try
        {
            return await connection.ExecuteScalarAsync<int>("""
                INSERT INTO machines
                    (serial_number, name, type, engine_hours, last_service_hours, service_interval_hours)
                VALUES
                    (@SerialNumber, @Name, @Type, @EngineHours, @LastServiceHours, @ServiceIntervalHours);
                SELECT LAST_INSERT_ID();
                """,
                new
                {
                    request.SerialNumber,
                    request.Name,
                    Type = request.Type.ToString(),
                    request.EngineHours,
                    request.LastServiceHours,
                    request.ServiceIntervalHours
                });
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            return null;
        }
    }

    public async Task<bool> DeleteAsync(int id)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        return await connection.ExecuteAsync("DELETE FROM machines WHERE id = @id", new { id }) > 0;
    }
}

using Dapper;
using FleetTrack.Api.Domain;
using MySqlConnector;

namespace FleetTrack.Api.Data;

/// <summary>Creates the tables on startup and, if asked, adds demo machines to an empty database.</summary>
public class DatabaseSetup(MySqlDataSource dataSource, MachineRepository machines)
{
    public async Task CreateTablesAsync()
    {
        var assembly = typeof(DatabaseSetup).Assembly;
        await using var stream = assembly.GetManifestResourceStream("FleetTrack.Api.Data.schema.sql")!;
        using var reader = new StreamReader(stream);

        await using var connection = await dataSource.OpenConnectionAsync();
        await connection.ExecuteAsync(await reader.ReadToEndAsync());
    }

    public async Task AddDemoDataAsync()
    {
        if ((await machines.GetAllAsync()).Count > 0) return;

        await machines.CreateAsync(new("TR-1001", "North field tractor", MachineType.Tractor, 1240, 1000, 250));
        await machines.CreateAsync(new("TR-1002", "Alfalfa tractor", MachineType.Tractor, 310, 250, 250));
        await machines.CreateAsync(new("HV-2001", "Corn harvester", MachineType.Harvester, 2095, 1800, 300));
        await machines.CreateAsync(new("SP-3001", "Cotton sprayer", MachineType.Sprayer, 560, 400, 200));
    }
}

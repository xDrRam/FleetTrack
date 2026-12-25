using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using MySqlConnector;

namespace FleetTrack.Tests;

/// <summary>Runs the real API against a temporary MySQL database that is deleted at the end.</summary>
public class FleetApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _databaseName = $"fleettrack_test_{Guid.NewGuid():N}";

    private static string ServerConnection =>
        Environment.GetEnvironmentVariable("FLEETTRACK_TEST_DB")
        ?? throw new InvalidOperationException("Set FLEETTRACK_TEST_DB to run these tests. See README.md.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connection = new MySqlConnectionStringBuilder(ServerConnection) { Database = _databaseName };
        builder.UseSetting("ConnectionStrings:Default", connection.ConnectionString);
        builder.UseSetting("Simulator:Enabled", "false");
        builder.UseSetting("DemoData", "false");
    }

    public Task InitializeAsync() => RunAsync($"CREATE DATABASE `{_databaseName}`");

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await RunAsync($"DROP DATABASE `{_databaseName}`");
    }

    private static async Task RunAsync(string sql)
    {
        await using var connection = new MySqlConnection(ServerConnection);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

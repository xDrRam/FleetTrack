using System.Text.Json.Serialization;
using Dapper;
using FleetTrack.Api.Data;
using FleetTrack.Api.Endpoints;
using FleetTrack.Api.Simulation;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "Set the ConnectionStrings__Default environment variable. See README.md.");

// Dates are stored in UTC. This makes the API return them with a "Z" so browsers convert them.
connectionString = new MySqlConnectionStringBuilder(connectionString)
{
    DateTimeKind = MySqlDateTimeKind.Utc
}.ConnectionString;

// Lets Dapper map engine_hours to EngineHours.
DefaultTypeMap.MatchNamesWithUnderscores = true;

builder.Services.AddMySqlDataSource(connectionString);
builder.Services.AddSingleton<MachineRepository>();
builder.Services.AddSingleton<TelemetryRepository>();
builder.Services.AddSingleton<DatabaseSetup>();
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

if (builder.Configuration.GetValue("Simulator:Enabled", false))
    builder.Services.AddHostedService<SimulatorWorker>();

var app = builder.Build();

var database = app.Services.GetRequiredService<DatabaseSetup>();
await database.CreateTablesAsync();
if (app.Configuration.GetValue("DemoData", false))
    await database.AddDemoDataAsync();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFleetEndpoints();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

// Makes the class visible to the integration tests.
public partial class Program;

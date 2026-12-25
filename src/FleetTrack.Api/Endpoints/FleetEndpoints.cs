using System.ComponentModel.DataAnnotations;
using FleetTrack.Api.Data;

namespace FleetTrack.Api.Endpoints;

public static class FleetEndpoints
{
    public static void MapFleetEndpoints(this WebApplication app)
    {
        var machines = app.MapGroup("/api/machines");

        machines.MapGet("/", (MachineRepository repository) => repository.GetAllAsync());

        machines.MapGet("/{id:int}", async (int id, MachineRepository repository) =>
            await repository.GetAsync(id) is { } machine ? Results.Ok(machine) : Results.NotFound());

        machines.MapPost("/", async (CreateMachineRequest request, MachineRepository repository) =>
        {
            var id = await repository.CreateAsync(request);
            return id is null
                ? Results.Problem("That serial number is already registered.", statusCode: 409)
                : Results.Created($"/api/machines/{id}", await repository.GetAsync(id.Value));
        });

        machines.MapDelete("/{id:int}", async (int id, MachineRepository repository) =>
            await repository.DeleteAsync(id) ? Results.NoContent() : Results.NotFound());

        machines.MapGet("/{id:int}/readings",
            (int id, TelemetryRepository repository, [Range(1, 500)] int limit = 60) =>
                repository.GetReadingsAsync(id, limit));

        machines.MapPost("/{id:int}/readings",
            async (int id, CreateReadingRequest request, TelemetryRepository repository) =>
                ToResponse(await repository.AddReadingAsync(id, request)));

        machines.MapGet("/{id:int}/services",
            (int id, TelemetryRepository repository) => repository.GetServicesAsync(id));

        machines.MapPost("/{id:int}/services",
            async (int id, CreateServiceRequest request, TelemetryRepository repository) =>
                ToResponse(await repository.AddServiceAsync(id, request.Notes)));

        app.MapGet("/api/alerts",
            (TelemetryRepository repository, bool onlyOpen = true) => repository.GetAlertsAsync(onlyOpen));
    }

    private static IResult ToResponse(SaveResult result) => result switch
    {
        SaveResult.Saved => Results.NoContent(),
        SaveResult.MachineNotFound => Results.NotFound(),
        SaveResult.EngineHoursWentBack =>
            Results.Problem("Engine hours cannot be lower than the last value.", statusCode: 409),
        _ => throw new ArgumentOutOfRangeException(nameof(result))
    };
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FleetTrack.Api.Domain;

namespace FleetTrack.Tests;

public class FleetApiTests(FleetApiFactory factory) : IClassFixture<FleetApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Created_machine_can_be_read_back()
    {
        var id = await CreateMachineAsync();
        var machine = await GetMachineAsync(id);

        Assert.Equal(MachineType.Tractor, machine.Type);
        Assert.Equal(1000, machine.EngineHours);
        Assert.Equal(150, machine.HoursUntilService);
        Assert.Null(machine.FuelPercent);
    }

    [Fact]
    public async Task Repeated_serial_number_is_rejected()
    {
        var serial = NewSerial();
        await CreateMachineAsync(serial);

        var response = await _client.PostAsJsonAsync("/api/machines", NewMachine(serial));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_machine_and_reading_are_rejected()
    {
        var id = await CreateMachineAsync();
        var badMachine = new
        {
            serialNumber = NewSerial(), name = "Bad", type = "Tractor",
            engineHours = 10, lastServiceHours = 20, serviceIntervalHours = 250
        };

        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PostAsJsonAsync("/api/machines", badMachine)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendReadingAsync(id, 1001, fuel: 120)).StatusCode);
    }

    [Fact]
    public async Task Text_with_sql_is_stored_as_plain_text()
    {
        const string attack = "x'); DROP TABLE machines; --";
        var id = await CreateMachineAsync(name: attack);

        Assert.Equal(attack, (await GetMachineAsync(id)).Name);
    }

    [Fact]
    public async Task Engine_hours_cannot_go_back()
    {
        var id = await CreateMachineAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await SendReadingAsync(id, 999)).StatusCode);
        Assert.Equal(1000, (await GetMachineAsync(id)).EngineHours);
    }

    [Fact]
    public async Task Readings_are_returned_oldest_first_and_limited()
    {
        var id = await CreateMachineAsync();
        foreach (var hours in new[] { 1001, 1002, 1003 }) await SendReadingAsync(id, hours);

        var readings = await _client.GetFromJsonAsync<List<Reading>>($"/api/machines/{id}/readings?limit=2", Json);

        Assert.Equal([1002m, 1003m], readings!.Select(r => r.EngineHours));
        Assert.Equal(DateTimeKind.Utc, readings![0].RecordedAt.Kind);
    }

    [Fact]
    public async Task Low_fuel_alert_opens_once_and_resolves_after_refueling()
    {
        var id = await CreateMachineAsync();

        await SendReadingAsync(id, 1001, fuel: 10);
        await SendReadingAsync(id, 1002, fuel: 9);
        Assert.Equal(AlertType.LowFuel, Assert.Single(await GetOpenAlertsAsync(id)).Type);

        await SendReadingAsync(id, 1003, fuel: 100);
        Assert.Empty(await GetOpenAlertsAsync(id));
    }

    [Fact]
    public async Task Readings_sent_at_the_same_time_create_a_single_alert()
    {
        var id = await CreateMachineAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => SendReadingAsync(id, 1001, fuel: 5)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Single(await GetOpenAlertsAsync(id));
    }

    [Fact]
    public async Task Logging_a_service_resolves_the_alert_and_restarts_the_interval()
    {
        var id = await CreateMachineAsync();
        await SendReadingAsync(id, 1150);
        Assert.Equal(AlertType.ServiceDue, Assert.Single(await GetOpenAlertsAsync(id)).Type);

        var response = await _client.PostAsJsonAsync($"/api/machines/{id}/services", new { notes = "Oil change" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await GetOpenAlertsAsync(id));
        Assert.Equal(250, (await GetMachineAsync(id)).HoursUntilService);
        var services = await _client.GetFromJsonAsync<List<ServiceRecord>>($"/api/machines/{id}/services", Json);
        Assert.Equal(1150, Assert.Single(services!).EngineHours);
    }

    [Fact]
    public async Task Deleted_machine_is_gone_with_its_data()
    {
        var id = await CreateMachineAsync();
        await SendReadingAsync(id, 1001, fuel: 5);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/machines/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/machines/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendReadingAsync(id, 1002)).StatusCode);
        Assert.Empty(await GetOpenAlertsAsync(id));
    }

    private static string NewSerial() => $"T-{Guid.NewGuid():N}";

    // Last service at 900 with a 250 hour interval, so the next one is due at 1150.
    private static object NewMachine(string serial, string name = "Test tractor") => new
    {
        serialNumber = serial, name, type = "Tractor",
        engineHours = 1000, lastServiceHours = 900, serviceIntervalHours = 250
    };

    private async Task<int> CreateMachineAsync(string? serial = null, string name = "Test tractor")
    {
        var response = await _client.PostAsJsonAsync("/api/machines", NewMachine(serial ?? NewSerial(), name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MachineSummary>(Json))!.Id;
    }

    private Task<HttpResponseMessage> SendReadingAsync(int id, decimal hours, decimal fuel = 60, decimal temp = 90) =>
        _client.PostAsJsonAsync($"/api/machines/{id}/readings",
            new { engineHours = hours, fuelPercent = fuel, coolantTempC = temp });

    private async Task<MachineSummary> GetMachineAsync(int id) =>
        (await _client.GetFromJsonAsync<MachineSummary>($"/api/machines/{id}", Json))!;

    private async Task<List<Alert>> GetOpenAlertsAsync(int id) =>
        (await _client.GetFromJsonAsync<List<Alert>>("/api/alerts", Json))!.Where(a => a.MachineId == id).ToList();
}

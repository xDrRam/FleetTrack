# FleetTrack

[![CI](https://github.com/xDrRam/FleetTrack/actions/workflows/ci.yml/badge.svg)](https://github.com/xDrRam/FleetTrack/actions/workflows/ci.yml)

FleetTrack monitors farm machinery. It receives sensor readings from tractors, harvesters and sprayers, opens an alert when something is wrong, and tells you when each machine needs service.

![Dashboard showing a harvester with its engine hours, fuel and temperature charts, and service status](docs/dashboard.png)

*The machines and readings in the demo are simulated.*

## Features

- Live dashboard with engine hours, fuel and coolant temperature
- Alerts for low fuel, high temperature and overdue service, which close on their own when the problem ends
- Service history for each machine
- Sensor simulator, so you can try everything without real hardware

## Run it

You need Docker.

```bash
git clone https://github.com/xDrRam/FleetTrack.git
cd FleetTrack
cp .env.example .env     # then choose your own passwords in .env
docker compose up --build
```

Open <http://localhost:8080>.

## How it works

```mermaid
flowchart LR
    S[Sensor simulator] --> T[Save reading]
    H[HTTP API] --> T
    T --> R[Alert rules]
    R --> D[(MySQL)]
    D --> W[Web dashboard]
```

| Part | Technology |
|---|---|
| API | C#, ASP.NET Core 10 minimal APIs |
| Data | MySQL, Dapper, parameterized SQL |
| Dashboard | HTML, CSS and JavaScript, no framework |
| Tests | xUnit, against a real MySQL database |
| Delivery | Docker Compose, GitHub Actions |

### Design decisions

**Alerts open and close at different limits.** A low fuel alert opens below 15% and closes at 25%. With a single limit, a sensor moving between 14.9% and 15.1% would create a new alert every few seconds.

**A reading and its alerts are saved in one transaction.** The transaction locks the machine row with `SELECT ... FOR UPDATE`. Two readings that arrive together cannot create the same alert twice. A test sends ten at once to check this.

**The alert rules do not use the database.** They are a plain function in [`AlertRules.cs`](src/FleetTrack.Api/Domain/AlertRules.cs), so their tests are short and fast.

## API

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/machines` | List machines with their latest values |
| POST | `/api/machines` | Add a machine |
| GET, DELETE | `/api/machines/{id}` | Read or delete a machine |
| GET, POST | `/api/machines/{id}/readings` | Read or send sensor readings |
| GET, POST | `/api/machines/{id}/services` | Read or log services |
| GET | `/api/alerts?onlyOpen=true` | List alerts |

```bash
curl -X POST http://localhost:8080/api/machines/1/readings \
  -H "Content-Type: application/json" \
  -d '{"engineHours": 5000, "fuelPercent": 12, "coolantTempC": 91}'
```

## Tests

You need the .NET 10 SDK and a MySQL server where the user can create databases. The tests create a temporary database and delete it at the end.

```bash
export FLEETTRACK_TEST_DB="Server=127.0.0.1;User ID=root;Password=YOUR_PASSWORD"
dotnet test
```

## Known limits

- There is no login yet. Docker Compose publishes the app only on your own computer for that reason.
- Old readings are never deleted, so the table keeps growing.
- The dashboard asks for new data every three seconds instead of receiving it with WebSockets.

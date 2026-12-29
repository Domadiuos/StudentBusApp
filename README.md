# StudentBus

StudentBus is a school transportation operations system with an ASP.NET Core
API, a PostgreSQL database, and a browser-based administration interface. It
organizes student, route, bus, driver, supervisor, and trip records; records
QR-token boarding scans; and gives administrators operational summaries and
exception records.

The repository contains backend workflows and an administration UI. It does
not include a separate mobile supervisor/scanning application.

## Live Demo

Try the [deployed online demo](https://studentbusapp-production-2e450.containers.snapdeploy.app/#tripSelect).
Access may require valid login credentials.

## Problem and objectives

Transportation staff need a consistent way to manage scheduled trips and
record which students boarded. StudentBus provides:

- Central records for students and transportation resources.
- Morning and afternoon trip records, with explicit trip lifecycle actions.
- Opaque QR tokens for looking up active students at boarding time.
- A record of boarding outcomes, manual overrides, and selected failed scans.
- Administrator views of trips, activity, and items requiring attention.

This is an individual software project. The repository does not establish
that it is being used operationally by a real school.

## Features

### Student records

- Create students and generate a system student code and random QR token.
- List active students by default, or include inactive records.
- Deactivate a student or issue a replacement QR token (the previous token
  stops working).
- Return a QR image or a printable student ID card.
- Import students from the first worksheet of an Excel workbook. The import
  expects Arabic name and class headers (`الاسم` and `الفصل`); section may be
  read from `القسم` or `التخصص`. Grade is supplied separately. Active records
  with the same full name and class are skipped.

### Transportation operations

- Manage routes, buses, drivers, and supervisors.
- Create dated Morning and Afternoon trips, optionally assigning a bus and
  driver.
- Start and end trips; inspect trip details and boarding summaries.
- See dashboard totals, trip activity, recent boarding events, and exceptions.
- Automatically close a started trip after two hours without activity; this
  background check runs every five minutes.

### Boarding and exceptions

- Verify an active student's opaque QR token against a trip.
- Record Allowed, Denied, and OverrideAllowed boarding results.
- Prevent more than one boarding event for a student, date, and trip type.
- Allow an authorized supervisor to override a Denied event only with a
  non-empty reason, and record that override in the audit log.
- Record selected failed scans without storing the raw QR token.

## Architecture and request flow

The API serves both JSON endpoints and the static administration files from
the same ASP.NET Core application. Entity Framework Core persists application
records in PostgreSQL.

```mermaid
flowchart LR
    Browser["Admin browser<br/>HTML, CSS, JavaScript"] -->|Static pages and HTTP API| API["ASP.NET Core Web API"]
    Client["Authenticated API client<br/>for example, a supervisor scanner"] -->|Bearer session token<br/>JSON requests| API
    API --> Services["Application services<br/>QR, password, Excel, sessions"]
    API --> EF["Entity Framework Core"]
    EF --> DB[("PostgreSQL")]
```

For a boarding scan, an authenticated client sends a QR token and trip ID to
the API. The API resolves the active student, checks the trip and duplicate
event rules, applies the trip-type rule described in
[QR boarding workflow](#qr-boarding-workflow), and stores the result. A
successful scan becomes a `BoardingEvent`; unknown/inactive QR tokens and
invalid trip IDs are recorded separately as `ScanAttempt` records when
possible.

## Technology stack

| Technology | Purpose in this repository |
| --- | --- |
| C# and ASP.NET Core on .NET 8 | Web API, authentication, authorization, hosted background services, and static-file hosting |
| PostgreSQL | Persistent application database |
| Entity Framework Core and Npgsql | Object-relational mapping, PostgreSQL provider, and schema migrations |
| HTML, CSS, and JavaScript | Static administration pages served from `wwwroot` |
| Docker and Docker Compose | Containerized API and database; optional Caddy reverse proxy in the production Compose configuration |
| QRCoder | Generate PNG QR images from the student's QR token |
| ClosedXML | Read Excel workbooks for bulk student import |
| Swashbuckle / OpenAPI | Development-only Swagger UI and API description |

## Project structure

```text
.
├── docker-compose.yml
├── docker-compose.prod.yml
├── Caddyfile
├── smoke-test.sh
├── test-permissions.sh
└── src/
    └── StudentBusApp.Api/
        ├── Controllers/       # API modules
        ├── DTOs/              # Request and response records
        ├── Data/              # EF Core DbContext and entity configuration
        ├── Migrations/        # Versioned database schema changes
        ├── Models/            # Entities and domain enums
        ├── Services/          # Auth, QR, Excel, and background services
        ├── wwwroot/admin/     # Static administration UI
        ├── Program.cs         # Dependency setup, middleware, startup
        ├── appsettings.json   # Non-secret defaults
        ├── Dockerfile
        └── StudentBusApp.Api.csproj
```

## Database overview

The EF Core context is `AppDbContext`. Its main entities are:

| Entity | Purpose |
| --- | --- |
| `Student` | Student code, name, grade/class/section, active state, and current QR token |
| `Supervisor` | Staff identity, role, active state, and password hash |
| `Session` | Database-backed bearer session, expiry, and revocation state |
| `Route` | Named transportation route and active state |
| `Bus` | Vehicle number, seat-capacity value, and status |
| `Driver` | Driver name, phone, and active state |
| `Trip` | A route's Morning or Afternoon trip for a date, optional bus/driver/supervisor, and lifecycle timestamps |
| `BoardingEvent` | One student's recorded result for a date and trip type, including supervisor, trip, and optional override reason |
| `ScanAttempt` | Selected scans that did not become a boarding event; stores a reason and a short QR-token hash, not the raw token |
| `AuditLog` | Action details and timestamp; currently used by the manual boarding override workflow |

Important database constraints include unique student codes, QR tokens, and
supervisor usernames, plus a unique index on
`(StudentId, Date, TripType)` for boarding events. The models do not associate
students with assigned routes or buses. `Bus.SeatCapacity` is stored for
display/management but is not used to enforce boarding capacity.

## Authentication, authorization, and security

- `POST /api/supervisors/login` checks an active account and returns a
  random, database-backed bearer session token.
- Send the token on protected API requests as
  `Authorization: Bearer <token>`. Sessions expire after 12 hours.
- Logout revokes the current session. Changing a password revokes that
  supervisor's active sessions; deactivating a supervisor does the same.
- Passwords are stored as salted PBKDF2-SHA256 hashes. QR tokens are random
  opaque values; student details are not embedded in the QR code.
- Login attempts are rate-limited to five attempts per minute per client IP.
- Forwarded client IP/protocol headers are trusted only from explicitly configured proxy IPs (`ForwardedHeaders:KnownProxies`); do not configure this unless the API is behind a known reverse proxy.
- Password-hash verification rejects malformed stored hash values without allowing parse errors to escape the authentication flow.
- Read endpoints generally require an authenticated session. Mutations are
  generally restricted to the `Admin` role; the endpoint table below notes
  important exceptions.
- The browser admin UI stores its bearer token in `sessionStorage` by
  default, or `localStorage` when “Remember me” is selected.

These are implementation details, not a claim that the application has
received a production security review. Use HTTPS and protect credentials and
QR tokens in any deployment.

## API modules and important endpoints

All API paths are relative to the API origin, for example
`http://localhost:8080`. Except for login, endpoints below require a bearer
session. `Admin` means the session must have the Admin role; `Supervisor or
Admin` means either authenticated role is accepted.

| Module | Important endpoints | Access |
| --- | --- | --- |
| Supervisors / sessions | `POST /api/supervisors/login`, `POST /api/supervisors/logout`, `GET /api/supervisors`, `POST /api/supervisors`, `PATCH /api/supervisors/{id}`, `PATCH /api/supervisors/{id}/deactivate`, `PATCH /api/supervisors/{id}/password` | Login is anonymous; listing and logout require authentication; create/update/deactivate and get by ID require Admin; password change is self-service or Admin |
| Students | `GET /api/students?activeOnly=false`, `GET /api/students/{id}`, `POST /api/students`, `POST /api/students/import`, `PUT /api/students/{id}/deactivate`, `POST /api/students/{id}/reissue-qr`, `GET /api/students/{id}/qr-image`, `GET /api/students/{id}/id-card` | Student reads require authentication; create/import/deactivate/reissue and QR image/ID-card access require Admin |
| Routes | `GET /api/routes`, `GET /api/routes/{id}`, `POST /api/routes`, `PUT /api/routes/{id}`, `PUT /api/routes/{id}/activate`, `PUT /api/routes/{id}/deactivate` | Reads require authentication; writes require Admin |
| Buses | `GET /api/buses`, `GET /api/buses/{id}`, `POST /api/buses`, `PUT /api/buses/{id}`, `PUT /api/buses/{id}/status` | Reads require authentication; writes require Admin |
| Drivers | `GET /api/drivers`, `POST /api/drivers`, `PUT /api/drivers/{id}/deactivate` | Reads require authentication; writes require Admin |
| Trips | `GET /api/trips?date=YYYY-MM-DD`, `POST /api/trips`, `GET /api/trips/{id}`, `GET /api/trips/{id}/summary`, `POST /api/trips/{id}/start`, `POST /api/trips/{id}/end`, `PUT /api/trips/{id}/assignment` | Authenticated; trip assignment changes require Admin |
| Boarding | `POST /api/boarding/scan`, `POST /api/boarding/override` | Supervisor or Admin |
| Dashboard | `GET /api/dashboard` (summary), `GET /api/dashboard/live`, `GET /api/dashboard/recent-activity` | Admin |
| Exceptions | `GET /api/exceptions`, `GET /api/exceptions/{key}` | Admin |

`POST /api/trips` is available to any authenticated role, although trip
creation controls in the administration UI are Admin-only. `GET /api/trips`
expects a `date`; dashboard and exception endpoints accept optional date and
filter parameters. Consult Swagger for request and response schemas while
running in Development.

## Administration interface

The static interface is under `src/StudentBusApp.Api/wwwroot/admin/`. Open
`/admin/login.html` to sign in. The built navigation includes Dashboard,
Live Operations, Students, Routes, Buses, Supervisors, and Trips. It is
primarily designed for Admin accounts. Most management views require the
Admin role; the Trips and Supervisors pages also expose authenticated
read-only views to Supervisor accounts. Write controls are hidden for
non-admins, and the API independently enforces authorization.

The pages display dashboard counts and trip activity, and provide management
screens for routes, buses, supervisors, and trips. Student detail pages can
display/print a QR ID card and reissue a token.

The web UI is not a complete front end for every API capability. In
particular, student assignment values shown in student views are placeholders
and are not backed by student-route or student-bus assignments; the student
edit control is not connected to an update endpoint. The Exceptions API
exists, but its navigation item is disabled and the linked exception-detail
page is not present. History/reports and settings navigation are also marked
as forthcoming. QR scan endpoints are available to API clients; no separate
scanner application is included here.

## QR boarding workflow

Students receive a random QR token, and the QR image encodes that token only.
The client submits the token with a trip ID:

```http
POST /api/boarding/scan
Authorization: Bearer <session-token>
Content-Type: application/json

{"qrToken":"<student-qr-token>","tripId":123}
```

The API looks up an active student and an existing trip. An ended trip rejects
new scans. The scan endpoint does not require the trip to have been explicitly
started.

1. **Morning:** A valid, non-duplicate scan is recorded as `Allowed`.
2. **Afternoon:** The API looks for an Allowed or OverrideAllowed Morning
   event for the same student and date that is linked to a trip. A matching
   route produces `Allowed`. If the morning event is on a different route,
   the current code also returns `Allowed` and includes a message identifying
   the route mismatch. If no qualifying Morning event exists, it records
   `Denied`.
3. **Duplicate:** A student can have at most one boarding event per date and
   trip type, regardless of which trip was scanned. A repeat returns HTTP 409.
4. **Manual override:** A supervisor can change a Denied boarding event to
   `OverrideAllowed` only by submitting a reason. The reason is saved with the
   event and in an `AuditLog` entry.

The afternoon rule above describes the current implementation: a
cross-route Morning event is not denied. No assigned-student route check,
seat-capacity check, or additional boarding policy is enforced.

## Exceptions and audit trail

The API creates `ScanAttempt` entries for unrecognized QR tokens, inactive
students, and nonexistent trip IDs. The QR value itself is not stored; the
attempt records the failure reason and, when available, the first 12
hexadecimal characters of its SHA-256 hash. Logging is best-effort, so a
logging failure does not change the scan response.

Denied boarding events are also listed as exceptions. The Admin-only
`/api/exceptions` endpoint can filter by date and kind (`Denied`, `InvalidQr`,
`StudentInactive`, or `InvalidTrip`). Duplicate scans and scans rejected
because a trip has ended are not recorded as `ScanAttempt` entries by the
current code. The implemented audit action is `BoardingOverride`; the
existence of an `AuditLog` entity does not mean all administrative changes
are audited.

## Docker setup

Docker Compose reads `.env` from the repository root. Create it locally and
set a strong `POSTGRES_PASSWORD` value before starting the stack. Do not
commit `.env`.

```dotenv
POSTGRES_PASSWORD=replace-with-a-strong-local-password
```

Start the API and database:

```bash
docker compose up --build -d
docker compose ps
```

The API applies pending EF Core migrations when it starts. The PostgreSQL port is bound to `127.0.0.1` only, so it is not exposed on public network interfaces by this local Compose file.

| Service | Local address | Container port |
| --- | --- | --- |
| API | `http://localhost:8080` | `8080` |
| PostgreSQL | `localhost:5433` | `5432` |

In the default Compose configuration, open the admin sign-in at
`http://localhost:8080/admin/login.html`. Swagger is available at
`http://localhost:8080/swagger` because this Compose service sets
`ASPNETCORE_ENVIRONMENT=Development`. Swagger is not enabled by
`docker-compose.prod.yml`.

### Optional local .NET run

Install the .NET 8 SDK and have the Compose PostgreSQL service running:

```bash
docker compose up -d db
```

From `src/StudentBusApp.Api`, set a connection string for the database
published on host port `5433`, then run the API. The `.env` file is read by
Compose, not by `dotnet run`; configure the local process separately. In
PowerShell:

```powershell
Set-Location .\src\StudentBusApp.Api
$env:ConnectionStrings__Default = 'Host=localhost;Port=5433;Database=studentbus;Username=studentbus;Password=<your-POSTGRES_PASSWORD>'
$env:ASPNETCORE_URLS = 'http://localhost:5000'
dotnet run -- seed-admin
dotnet run
```

The first command applies migrations and prompts for the initial Admin; after
it exits, the second starts the API. Replace the password placeholder
locally; do not put a real password in source control. The local API URL in
this example is `http://localhost:5000`.

### Production Compose configuration

`docker-compose.prod.yml` runs the API in Production behind Caddy. It does not
publish PostgreSQL or the API port to the host; Caddy publishes ports 80 and
443 and proxies to the API on container port 8080. This configuration also
requires `POSTGRES_PASSWORD` and `DOMAIN` in the root `.env` file. Caddy uses a fixed address on a dedicated Compose subnet, and the API trusts forwarded headers only from that Caddy address. Point the
domain to the host and satisfy Caddy's certificate requirements before using
it. This describes the checked-in configuration, not a deployment status or
a production-readiness guarantee.

## Configuration

| Setting | Source | Purpose |
| --- | --- | --- |
| `POSTGRES_PASSWORD` | Required by both Compose files through root `.env` | PostgreSQL password and API database connection password |
| `DOMAIN` | Used by `docker-compose.prod.yml` and `Caddyfile` | Caddy site address for the reverse proxy |
| `ConnectionStrings__Default` | ASP.NET Core configuration environment variable | Overrides the API's `ConnectionStrings:Default` setting; Compose sets it to connect to service `db` on port `5432` |
| `ASPNETCORE_ENVIRONMENT` | Compose service environment | Development in `docker-compose.yml`; Production in `docker-compose.prod.yml` |
| `ASPNETCORE_URLS` | Dockerfile runtime default | Binds the container API to `http://+:8080` |

`appsettings.json` contains the non-container default connection host and
port (`localhost:5433`) but does not contain a database password. Do not
place credentials or tokens in committed configuration.

## Migrations and initial administrator

The repository includes EF Core migrations under
`src/StudentBusApp.Api/Migrations/`. `Program.cs` calls
`Database.Migrate()` during API startup, so the existing migrations are
applied automatically before the API begins serving requests. No separate
`dotnet ef database update` step is required for the setup above.

Create the first Admin interactively after the database is available:

```bash
docker compose run --rm api seed-admin
```

The command prompts for username, full name, phone, and password. It rejects
an empty username, an existing username, and passwords shorter than eight
characters. The password is hashed before it is stored. The initial Admin is
needed to sign in and create Supervisor accounts from the admin interface.
Do not use a default or shared credential.

## Automated smoke testing

`smoke-test.sh` is a Bash/curl/Python 3 workflow test for an already-running
API. The script defaults to `http://127.0.0.1:5000`; with the default Docker
Compose stack, pass the API's published port explicitly:

```bash
BASE=http://127.0.0.1:8080 bash ./smoke-test.sh
```

It prompts for Admin and Supervisor credentials (or accepts `ADMIN_USER`,
`ADMIN_PASS`, `SUP_USER`, and `SUP_PASS` in the process environment). Its
checks cover static pages, login and bad credentials, authentication and
role restrictions, Admin reads, route and trip creation, trip validation and
lifecycle behavior, and invalid QR scans. When test-student creation returns
both a student ID and QR token, it also checks a real scan, a duplicate scan,
the trip boarding summary, and trip details; the summary-count assertion runs
when the scan result is Allowed. Other checks cover dashboard access,
concurrent creation of the same trip, completed/inactive-route behavior, and
logout/revocation.

This is an integration smoke script, not a unit-test suite. It writes test
routes and a test student to the target database; its cleanup deactivates
those records rather than deleting them. Use a disposable or test database
and review the target URL before running it. The script refuses non-local
URLs unless `ALLOW_REMOTE=1` is set. Its concurrent trip check also exercises
an area that has a known limitation described below.

## Implementation status and limitations

Implemented backend areas include session authentication, role-protected
management APIs, QR token generation and validation, trip lifecycle, manual
overrides, selected scan-failure logging, dashboard endpoints, Excel import,
and database migrations. Static Admin pages exist for several operational
areas, but some UI controls and navigation are incomplete as noted above.

Current limitations verified in the code:

- Student route/bus assignments are not modeled; placeholder assignments in
  student pages are not real records.
- Bus seat capacity is stored but is not enforced during boarding.
- The afternoon path allows a student whose qualifying Morning event was on
  another route; it returns a route-mismatch message rather than denying.
- Trip creation checks for an existing route/type/date trip in application
  code, but the schema has no corresponding unique database index. Concurrent
  create requests can therefore race; the smoke script tests for this case.
- The repository does not include a dedicated supervisor scanning client,
  unit-test project, exception-management page, or history/reporting UI.
- No school information system, GPS, messaging, or n8n integration is
  implemented in the audited source.

These are descriptions of the current code, not a list of guarantees or
deployment claims.

## Author and repository

- **Author:** Not identified in the repository files inspected.
- **Repository:** [Domadiuos/StudentBusApp](https://github.com/Domadiuos/StudentBusApp)
- **Repository owner:** [Domadiuos](https://github.com/Domadiuos)

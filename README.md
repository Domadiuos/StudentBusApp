<!--
  StudentBus — project README
  Keep this page factual: describe implemented functionality and known limitations.
-->

<div align="center">

# StudentBus

### School transportation operations, organized in one place.

A backend-driven school transportation system for managing students, routes, buses, drivers, supervisors, trips, and QR-based boarding records.

[**Open the live demo**](https://studentbusapp-production-2e450.containers.snapdeploy.app/#tripSelect)
·
[**View the source code**](https://github.com/Domadiuos/StudentBusApp)

<br/>

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-Backend-239120?logo=csharp&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-Database-4169E1?logo=postgresql&logoColor=white)
![Entity Framework Core](https://img.shields.io/badge/EF%20Core-ORM-512BD4)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)

</div>

---

## Overview

StudentBus brings the main parts of school transportation administration into a single system. Administrators can manage student records and transportation resources, organize daily trips, and review boarding activity. Supervisors can record boarding scans and, when permitted, override a denied result with a documented reason.

The application consists of an **ASP.NET Core Web API**, a **PostgreSQL** database, and a browser-based administration interface served by the API.

> StudentBus is an independent software project. It is not represented as an officially adopted or operational system at a school.

## What it does

| Area | Capabilities |
| --- | --- |
| **Student management** | Create and deactivate student records, generate student codes, issue QR credentials, and import students from Excel |
| **Transportation resources** | Manage routes, buses, drivers, and supervisor accounts |
| **Trip operations** | Create dated morning and afternoon trips, assign resources, start and end trips, and inspect trip summaries |
| **QR boarding** | Validate student QR credentials and record boarding outcomes |
| **Operational visibility** | Review dashboard totals, recent activity, and exception records |
| **Account security** | Role-based access, expiring sessions, password hashing, and login rate limiting |

## How a boarding scan works

1. An authenticated supervisor client submits a student's QR token and the selected trip.
2. The API checks that the student is active and the trip is valid.
3. The system applies the morning/afternoon boarding policy and checks for duplicate boarding records.
4. The result is saved as a boarding event. A denied event can be overridden by an authorized supervisor with a required reason; the override is recorded in the audit log.

The QR code contains a random opaque token, not the student's personal information.

### Boarding outcomes

- `Allowed` — the scan is accepted.
- `Denied` — the scan is rejected by the current boarding policy.
- `OverrideAllowed` — an authorized supervisor overrides a denial and supplies a reason.

The current afternoon policy allows a student with a qualifying morning boarding record on a different route, while returning a route-mismatch message for the supervisor. A student with no qualifying morning record is denied. This describes the implemented school-specific behavior; it is not a route-assignment or seat-capacity enforcement system.

## Architecture

The API serves both JSON endpoints and the static administration interface. Entity Framework Core handles persistence through PostgreSQL.

```mermaid
flowchart LR
    Admin["Admin browser"] -->|Pages and API requests| API["ASP.NET Core Web API"]
    Supervisor["Authenticated supervisor client"] -->|Bearer token and scan request| API
    API --> Services["Application services"]
    API --> EF["Entity Framework Core"]
    EF --> DB[("PostgreSQL")]
```

### Technology

| Technology | Use |
| --- | --- |
| C# / ASP.NET Core 8 | API, authentication, authorization, and background services |
| PostgreSQL | Relational database |
| Entity Framework Core / Npgsql | Data access and schema migrations |
| HTML, CSS, JavaScript | Browser-based administration UI |
| Docker Compose | Local and production-oriented container configurations |
| QRCoder | QR image generation |
| ClosedXML | Excel workbook parsing |
| Caddy | Optional reverse proxy in the production Compose setup |

## Security and data handling

- Passwords are stored as salted PBKDF2-SHA256 hashes.
- QR credentials are generated using cryptographically secure random bytes.
- Bearer sessions are stored in the database, expire after 12 hours, and can be revoked.
- Login requests are rate-limited.
- Administrative mutations are role-restricted; QR image and printable ID-card access are Admin-only.
- Excel imports are limited to `.xlsx` files up to 10 MB.
- Selected failed scans store a short hash of the QR token rather than the raw token.
- Manual boarding overrides require a reason and create an audit entry.

These are implementation details, not a claim that the application has completed an independent security assessment. Deployments should use HTTPS and protect database credentials and QR credentials.

## Project structure

```text
StudentBusApp/
├── .github/workflows/       # GitHub Actions workflow
├── src/
│   └── StudentBusApp.Api/
│       ├── Controllers/     # API endpoints
│       ├── DTOs/            # Request and response models
│       ├── Data/             # EF Core DbContext
│       ├── Migrations/      # Database schema migrations
│       ├── Models/          # Entities and enums
│       ├── Services/        # Authentication, QR, Excel, background jobs
│       └── wwwroot/admin/   # Administration interface
├── docker-compose.yml
├── docker-compose.prod.yml
├── Caddyfile
├── smoke-test.sh
└── README.md
```

## Run locally

### Requirements

- Docker Desktop with Docker Compose
- A local `.env` file containing a PostgreSQL password

Create `.env` in the repository root:

```dotenv
POSTGRES_PASSWORD=replace-with-a-strong-local-password
```

Start the application:

```bash
docker compose up --build -d
docker compose ps
```

The API applies the checked-in EF Core migrations during startup.

| Service | Local address |
| --- | --- |
| Administration sign-in | http://localhost:8080/admin/login.html |
| API | http://localhost:8080 |
| PostgreSQL | localhost:5433 |

Create the first administrator interactively:

```bash
docker compose run --rm api seed-admin
```

The command prompts for the initial Admin account details. Do not use a default or shared password, and do not commit the `.env` file.

For a domain-based deployment behind Caddy, see `docker-compose.prod.yml` and `Caddyfile`. That configuration requires `POSTGRES_PASSWORD` and `DOMAIN` to be configured in the environment or root `.env` file.

## Current scope and limitations

The repository intentionally documents what is not implemented yet:

- There is no separate mobile supervisor/scanning application; QR scan endpoints are available to authenticated API clients.
- Student-to-route and student-to-bus assignments are not modeled.
- Bus seat capacity is stored but is not enforced during boarding.
- Some administration UI areas are incomplete, including exception management and history/reporting.
- There is no dedicated unit-test project. The repository includes an integration smoke-test script for an already-running API.
- Trip creation has an application-level duplicate check but no matching unique database constraint, so concurrent requests can race.
- GPS tracking, messaging, school information-system integration, and n8n integration are not implemented.

## Repository notes

- **Project:** Independent school transportation operations system
- **Primary backend:** C# / ASP.NET Core 8
- **Database:** PostgreSQL
- **Repository:** [Domadiuos/StudentBusApp](https://github.com/Domadiuos/StudentBusApp)
- **Demo:** [Open StudentBus](https://studentbusapp-production-2e450.containers.snapdeploy.app/#tripSelect)

---

<div align="center">

**StudentBus** · Built to explore practical backend engineering and real-world workflow design.

</div>

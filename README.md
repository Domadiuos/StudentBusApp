# Student Bus Attendance & Access Automation System

MVP scaffold: ASP.NET Core Web API + PostgreSQL + Docker.

## ⚠️ Open decision — must be resolved before Boarding logic is finalized

The blueprint (Sept 2026) states students can board **any** bus/route, and
Afternoon verification only checks "did this student have a Morning
BoardingEvent today" (date-level, not route-level).

This conflicts with an earlier statement that a student rides a **specific**
assigned route, and with the original problem described (a student who rode
in the morning losing their afternoon seat to someone who didn't). A
date-level check does not prevent a student from boarding a *different*
route's bus in the afternoon than the one they actually rode in the morning.

**Decide one:**
- **A — Any bus** (as currently written in the blueprint): simpler, matches
  the current document. `BoardingEvent.TripId` stays unused.
- **B — Same route/trip only**: Afternoon check must match the Morning
  event's `TripId`, not just the date. Schema already supports this
  (`BoardingEvent.TripId` is nullable and ready) — only the business-rule
  code in `BoardingController` (not yet written) needs to implement it.

Nothing below depends on this choice except the Boarding endpoints, which
are intentionally not yet implemented.

## What's built so far

- Entities: `Student`, `Supervisor`, `Driver`, `Bus`, `Route`, `Trip`,
  `BoardingEvent`, `AuditLog`
- `AppDbContext` with relationships, unique indexes (`StudentCode`,
  `QrToken`, `Username`), and a uniqueness constraint preventing duplicate
  same-day/same-`TripType` boarding events per student
- `QrTokenService`: generates opaque random QR tokens (no student data
  embedded) and `STU-XXXXXX` student codes
- `StudentsController`: create, list, get by id, deactivate, QR re-issue

## Not built yet (waiting on the open decision above, or later sprints)

- Supervisor login / authentication
- Boarding scan endpoints (Morning / Afternoon + Allow/Deny + manual
  override with `OverrideReason` + `AuditLog` entry)
- Excel import for bulk student creation
- Buses/Routes/Trips/Drivers CRUD endpoints
- History views, Dashboard, n8n integration

## Running locally

Requires the .NET 8 SDK (not available in the environment this was
generated in — untested by me, review before relying on it):

```bash
docker compose up -d db
cd src/StudentBusApp.Api
dotnet ef migrations add InitialCreate   # requires dotnet-ef tool
dotnet run
```

Or run everything in Docker:

```bash
docker compose up --build
```

API will be on `http://localhost:8080`, Swagger UI at `/swagger` in
Development.

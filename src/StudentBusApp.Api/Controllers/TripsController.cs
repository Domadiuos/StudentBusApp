using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/trips")]
[Authorize]
public class TripsController : ControllerBase
{
    private readonly AppDbContext _db;
    public TripsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TripResponse>>> GetByDate([FromQuery] DateOnly date)
    {
        var trips = await _db.Trips
            .Include(t => t.Route)
            .Where(t => t.Date == date)
            .Select(t => new TripResponse(t.Id, t.RouteId, t.Route!.Name, t.TripType, t.Date, t.BusId, t.DriverId, t.SupervisorId))
            .ToListAsync();
        return Ok(trips);
    }

    [HttpPost]
    public async Task<ActionResult<TripResponse>> Create([FromBody] CreateTripRequest request)
    {
        var supervisorId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var route = await _db.Routes.FindAsync(request.RouteId);
        if (route is null) return BadRequest("RouteId does not exist.");
        if (!route.Active) return BadRequest("Route is inactive.");


        if (!Enum.IsDefined(typeof(TripType), request.TripType))
            return BadRequest("TripType must be 1 (Morning) or 2 (Afternoon).");

        if (request.BusId is not null && !await _db.Buses.AnyAsync(b => b.Id == request.BusId))
            return BadRequest("BusId does not exist.");

        if (request.DriverId is not null && !await _db.Drivers.AnyAsync(d => d.Id == request.DriverId && d.Active))
            return BadRequest("DriverId does not exist or is inactive.");

        // Idempotent: one trip per route + type + date. A double tap, reload,
        // or "Change trip" round-trip returns the existing trip instead of duplicating it.
        var existing = await _db.Trips
            .Where(t => t.RouteId == request.RouteId && t.TripType == request.TripType && t.Date == request.Date)
            .OrderBy(t => t.Id)
            .FirstOrDefaultAsync();
        if (existing is not null)
        {
            if (existing.EndedAt is not null)
                return Conflict("This trip has already been completed today.");
            // Attach a bus/driver supplied now (e.g. by an admin) to the trip that already exists.
            if ((request.BusId is not null && existing.BusId != request.BusId) ||
                (request.DriverId is not null && existing.DriverId != request.DriverId))
            {
                existing.BusId = request.BusId ?? existing.BusId;
                existing.DriverId = request.DriverId ?? existing.DriverId;
                await _db.SaveChangesAsync();
            }
            return Ok(new TripResponse(existing.Id, existing.RouteId, route.Name, existing.TripType, existing.Date, existing.BusId, existing.DriverId, existing.SupervisorId));
        }

        var trip = new Trip
        {
            RouteId = request.RouteId,
            TripType = request.TripType,
            Date = request.Date,
            BusId = request.BusId,
            DriverId = request.DriverId,
            SupervisorId = supervisorId
        };

        _db.Trips.Add(trip);
        await _db.SaveChangesAsync();

        return Ok(new TripResponse(trip.Id, trip.RouteId, route.Name, trip.TripType, trip.Date, trip.BusId, trip.DriverId, trip.SupervisorId));
    }

    // Admin-only: change the bus/driver of an existing trip (Create ignores
    // them when the trip already exists). Ended trips are locked.
    [HttpPut("{id:int}/assignment")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<TripResponse>> UpdateAssignment(int id, [FromBody] UpdateTripAssignmentRequest request)
    {
        var trip = await _db.Trips.Include(t => t.Route).FirstOrDefaultAsync(t => t.Id == id);
        if (trip is null) return NotFound();

        if (trip.EndedAt is not null)
            return Conflict("Cannot change a trip that has already ended.");

        if (request.BusId is not null && !await _db.Buses.AnyAsync(b => b.Id == request.BusId))
            return BadRequest("BusId does not exist.");

        if (request.DriverId is not null && !await _db.Drivers.AnyAsync(d => d.Id == request.DriverId && d.Active))
            return BadRequest("DriverId does not exist or is inactive.");

        trip.BusId = request.BusId;
        trip.DriverId = request.DriverId;
        await _db.SaveChangesAsync();

        return Ok(new TripResponse(trip.Id, trip.RouteId, trip.Route!.Name, trip.TripType, trip.Date, trip.BusId, trip.DriverId, trip.SupervisorId));
    }

    // Marks the trip as physically started. Idempotency: calling this twice
    // returns 400 with code "AlreadyStarted" instead of silently resetting
    // the timestamp, so a reloaded app can detect "already running" and
    // just proceed to the scanner instead of erroring out.
    [HttpPost("{id:int}/start")]
    public async Task<ActionResult<TripLifecycleResponse>> Start(int id)
    {
        var trip = await _db.Trips.FindAsync(id);
        if (trip is null) return NotFound();

        if (trip.StartedAt is not null)
            return BadRequest(new { code = "AlreadyStarted", message = "Trip has already been started." });

        trip.StartedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(new TripLifecycleResponse(trip.Id, trip.StartedAt, trip.EndedAt));
    }

    // Marks the trip as finished. Only the supervisor's explicit "End Trip"
    // action calls this — a trip never auto-completes from inactivity, it
    // only goes Idle (see DashboardController's live-status logic).
    [HttpPost("{id:int}/end")]
    public async Task<ActionResult<TripLifecycleResponse>> End(int id)
    {
        var trip = await _db.Trips.FindAsync(id);
        if (trip is null) return NotFound();

        if (trip.StartedAt is null)
            return BadRequest(new { code = "NotStarted", message = "Trip has not been started yet." });
        if (trip.EndedAt is not null)
            return BadRequest(new { code = "AlreadyEnded", message = "Trip has already been ended." });

        trip.EndedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(new TripLifecycleResponse(trip.Id, trip.StartedAt, trip.EndedAt));
    }

    // Boarding summary for one trip — used by the End Trip confirmation
    // sheet. Computed live from BoardingEvents so it stays accurate even
    // if the supervisor's browser session was reloaded mid-trip.
    [HttpGet("{id}/summary")]
    public async Task<ActionResult<TripSummaryResponse>> GetSummary(int id)
    {
        var tripExists = await _db.Trips.AnyAsync(t => t.Id == id);
        if (!tripExists) return NotFound("Trip not found.");

        var events = await _db.BoardingEvents
            .Where(b => b.TripId == id)
            .Select(b => b.Result)
            .ToListAsync();

        var allowed = events.Count(r => r == BoardingResult.Allowed);
        var overrideAllowed = events.Count(r => r == BoardingResult.OverrideAllowed);
        var denied = events.Count(r => r == BoardingResult.Denied);

        return Ok(new TripSummaryResponse(id, events.Count, allowed, overrideAllowed, denied));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TripDetailResponse>> GetById(int id)
    {
        var trip = await _db.Trips
            .Include(t => t.Route)
            .Include(t => t.Bus)
            .Include(t => t.Driver)
            .Include(t => t.Supervisor)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (trip is null) return NotFound();

        var events = await _db.BoardingEvents
            .Where(b => b.TripId == id)
            .Select(b => b.Result)
            .ToListAsync();

        var allowed = events.Count(r => r == BoardingResult.Allowed);
        var overrideAllowed = events.Count(r => r == BoardingResult.OverrideAllowed);
        var denied = events.Count(r => r == BoardingResult.Denied);
        var lastScan = await _db.BoardingEvents
            .Where(b => b.TripId == id)
            .MaxAsync(b => (DateTime?)b.CreatedAt);

        return Ok(new TripDetailResponse(
            trip.Id, trip.RouteId, trip.Route!.Name, trip.TripType, trip.Date,
            trip.BusId, trip.Bus?.VehicleNumber,
            trip.DriverId, trip.Driver?.Name,
            trip.SupervisorId, trip.Supervisor?.Name,
            events.Count, allowed, overrideAllowed, denied,
            trip.StartedAt, trip.EndedAt,
            TripStatus.Compute(trip.StartedAt, trip.EndedAt, lastScan, DateTime.UtcNow)));
    }
}

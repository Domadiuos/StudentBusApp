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

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<TripResponse>> Create([FromBody] CreateTripRequest request)
    {
        var supervisorId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var route = await _db.Routes.FindAsync(request.RouteId);
        if (route is null) return BadRequest("RouteId does not exist.");

        if (request.BusId is not null && !await _db.Buses.AnyAsync(b => b.Id == request.BusId))
            return BadRequest("BusId does not exist.");

        if (request.DriverId is not null && !await _db.Drivers.AnyAsync(d => d.Id == request.DriverId && d.Active))
            return BadRequest("DriverId does not exist or is inactive.");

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
}

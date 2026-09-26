using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/trips")]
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
        var route = await _db.Routes.FindAsync(request.RouteId);
        if (route is null) return BadRequest("RouteId does not exist.");

        var trip = new Trip
        {
            RouteId = request.RouteId,
            TripType = request.TripType,
            Date = request.Date,
            BusId = request.BusId,
            DriverId = request.DriverId,
            SupervisorId = request.SupervisorId
        };

        _db.Trips.Add(trip);
        await _db.SaveChangesAsync();

        return Ok(new TripResponse(trip.Id, trip.RouteId, route.Name, trip.TripType, trip.Date, trip.BusId, trip.DriverId, trip.SupervisorId));
    }
}

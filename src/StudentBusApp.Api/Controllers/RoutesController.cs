using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/routes")]
[Authorize]
public class RoutesController : ControllerBase
{
    // Kept in sync with DashboardController.LiveWindowMinutes by convention,
    // not by shared code — both encode the same "~20 min route" assumption.
    private const int LiveWindowMinutes = 15;

    private readonly AppDbContext _db;
    public RoutesController(AppDbContext db) => _db = db;

    private class TodayTripRow
    {
        public int Id { get; set; }
        public int RouteId { get; set; }
        public TripType TripType { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public string? BusVehicleNumber { get; set; }
        public string? SupervisorName { get; set; }
    }

    private async Task<(List<TodayTripRow> trips, Dictionary<int, DateTime> lastScanByTrip)> LoadTodayTripDataAsync(DateOnly day)
    {
        var trips = await _db.Trips
            .Where(t => t.Date == day)
            .Select(t => new TodayTripRow
            {
                Id = t.Id,
                RouteId = t.RouteId,
                TripType = t.TripType,
                StartedAt = t.StartedAt,
                EndedAt = t.EndedAt,
                BusVehicleNumber = t.Bus != null ? t.Bus.VehicleNumber : null,
                SupervisorName = t.Supervisor != null ? t.Supervisor.Name : null
            })
            .ToListAsync();

        var lastScanByTrip = await _db.BoardingEvents
            .Where(b => b.Date == day && b.TripId != null)
            .GroupBy(b => b.TripId)
            .Select(g => new { TripId = g.Key!.Value, LastScan = g.Max(b => b.CreatedAt) })
            .ToDictionaryAsync(x => x.TripId, x => x.LastScan);

        return (trips, lastScanByTrip);
    }

    // If a route somehow has more than one trip of the same type on the
    // same day, this takes the first found — the current app only ever
    // creates one Morning + one Afternoon trip per route per day.
    private RouteTripInfo BuildTripInfo(
        List<TodayTripRow> todayTrips, Dictionary<int, DateTime> lastScanByTrip,
        int routeId, TripType type, DateTime cutoff)
    {
        var trip = todayTrips.FirstOrDefault(t => t.RouteId == routeId && t.TripType == type);
        if (trip is null) return new RouteTripInfo(null, null, null, "NotScheduled");

        string status;
        if (trip.EndedAt is not null) status = "Completed";
        else if (trip.StartedAt is null) status = "NotStarted";
        else
        {
            var isRecent = lastScanByTrip.TryGetValue(trip.Id, out var lastScan) && lastScan >= cutoff;
            status = isRecent ? "Live" : "Idle";
        }

        return new RouteTripInfo(trip.Id, trip.BusVehicleNumber, trip.SupervisorName, status);
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<RouteListItemResponse>>> GetAll()
    {
        var day = DateOnly.FromDateTime(DateTime.Now);
        var (todayTrips, lastScanByTrip) = await LoadTodayTripDataAsync(day);
        var cutoff = DateTime.UtcNow.AddMinutes(-LiveWindowMinutes);

        var routes = await _db.Routes.OrderBy(r => r.Name).ToListAsync();

        var result = routes.Select(r => new RouteListItemResponse(
            r.Id, r.Name, r.Description, r.Active,
            BuildTripInfo(todayTrips, lastScanByTrip, r.Id, TripType.Morning, cutoff),
            BuildTripInfo(todayTrips, lastScanByTrip, r.Id, TripType.Afternoon, cutoff)));

        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RouteDetailResponse>> GetById(int id)
    {
        var route = await _db.Routes.FindAsync(id);
        if (route is null) return NotFound();

        var day = DateOnly.FromDateTime(DateTime.Now);
        var (todayTrips, lastScanByTrip) = await LoadTodayTripDataAsync(day);
        var cutoff = DateTime.UtcNow.AddMinutes(-LiveWindowMinutes);

        return Ok(new RouteDetailResponse(
            route.Id, route.Name, route.Description, route.Active,
            BuildTripInfo(todayTrips, lastScanByTrip, route.Id, TripType.Morning, cutoff),
            BuildTripInfo(todayTrips, lastScanByTrip, route.Id, TripType.Afternoon, cutoff)));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<RouteResponse>> Create([FromBody] CreateRouteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Name is required.");

        var route = new Models.Route { Name = request.Name.Trim(), Description = request.Description, Active = true };
        _db.Routes.Add(route);
        await _db.SaveChangesAsync();
        return Ok(new RouteResponse(route.Id, route.Name, route.Description, route.Active));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<RouteResponse>> Update(int id, [FromBody] UpdateRouteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Name is required.");

        var route = await _db.Routes.FindAsync(id);
        if (route is null) return NotFound();

        route.Name = request.Name.Trim();
        route.Description = request.Description;
        await _db.SaveChangesAsync();

        return Ok(new RouteResponse(route.Id, route.Name, route.Description, route.Active));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}/activate")]
    public async Task<IActionResult> Activate(int id)
    {
        var route = await _db.Routes.FindAsync(id);
        if (route is null) return NotFound();
        route.Active = true;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var route = await _db.Routes.FindAsync(id);
        if (route is null) return NotFound();
        route.Active = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

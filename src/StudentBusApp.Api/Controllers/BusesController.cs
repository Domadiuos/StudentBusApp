using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/buses")]
[Authorize]
public class BusesController : ControllerBase
{
    // Same ~20-minute route assumption used in DashboardController and
    // RoutesController — kept in sync by convention, not shared code.
    private const int LiveWindowMinutes = 15;

    private readonly AppDbContext _db;
    public BusesController(AppDbContext db) => _db = db;

    private class TodayTripRow
    {
        public int Id { get; set; }
        public int? BusId { get; set; }
        public int RouteId { get; set; }
        public string RouteName { get; set; } = "";
        public TripType TripType { get; set; }
        public string? DriverName { get; set; }
        public string? SupervisorName { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
    }

    private class TripAggregate
    {
        public int Processed { get; set; }
        public int Allowed { get; set; }
        public int NotAllowed { get; set; }
        public int Overrides { get; set; }
        public DateTime LastScan { get; set; }
    }

    private async Task<(List<TodayTripRow> trips, Dictionary<int, TripAggregate> aggregates)> LoadTodayTripDataAsync(DateOnly day)
    {
        var trips = await _db.Trips
            .Where(t => t.Date == day && t.BusId != null)
            .Select(t => new TodayTripRow
            {
                Id = t.Id,
                BusId = t.BusId,
                RouteId = t.RouteId,
                RouteName = t.Route!.Name,
                TripType = t.TripType,
                DriverName = t.Driver != null ? t.Driver.Name : null,
                SupervisorName = t.Supervisor != null ? t.Supervisor.Name : null,
                StartedAt = t.StartedAt,
                EndedAt = t.EndedAt
            })
            .ToListAsync();

        var aggregates = await _db.BoardingEvents
            .Where(b => b.Date == day && b.TripId != null)
            .GroupBy(b => b.TripId)
            .Select(g => new
            {
                TripId = g.Key!.Value,
                Processed = g.Count(),
                Allowed = g.Count(b => b.Result == BoardingResult.Allowed),
                NotAllowed = g.Count(b => b.Result == BoardingResult.Denied),
                Overrides = g.Count(b => b.Result == BoardingResult.OverrideAllowed),
                LastScan = g.Max(b => b.CreatedAt)
            })
            .ToDictionaryAsync(x => x.TripId, x => new TripAggregate
            {
                Processed = x.Processed,
                Allowed = x.Allowed,
                NotAllowed = x.NotAllowed,
                Overrides = x.Overrides,
                LastScan = x.LastScan
            });

        return (trips, aggregates);
    }

    private static BusTripInfo BuildTripInfo(TodayTripRow t, Dictionary<int, TripAggregate> aggregates, DateTime cutoff)
    {
        aggregates.TryGetValue(t.Id, out var agg);

        string status;
        if (t.EndedAt is not null) status = "Completed";
        else if (t.StartedAt is null) status = "NotStarted";
        else status = (agg is not null && agg.LastScan >= cutoff) ? "Live" : "Idle";

        return new BusTripInfo(
            t.Id, t.RouteId, t.RouteName, t.TripType,
            t.DriverName, t.SupervisorName,
            t.StartedAt, t.EndedAt,
            agg?.Processed ?? 0, agg?.Allowed ?? 0, agg?.NotAllowed ?? 0, agg?.Overrides ?? 0,
            status);
    }

    private static string ComputeDisplayStatus(BusStatus status, List<BusTripInfo> todayTrips)
    {
        if (status == BusStatus.Maintenance) return "Maintenance";
        if (status == BusStatus.Inactive) return "Inactive";
        var onTrip = todayTrips.Any(t => t.Status == "Live" || t.Status == "Idle");
        return onTrip ? "OnTrip" : "Available";
    }

    private static BusTripInfo? PickCurrentTrip(List<BusTripInfo> trips) =>
        trips.FirstOrDefault(t => t.Status == "Live")
        ?? trips.FirstOrDefault(t => t.Status == "Idle")
        ?? trips.Where(t => t.StartedAtUtc != null).OrderByDescending(t => t.StartedAtUtc).FirstOrDefault();

    [HttpGet]
    public async Task<ActionResult<IEnumerable<BusListItemResponse>>> GetAll()
    {
        var day = DateOnly.FromDateTime(DateTime.Now);
        var (todayTrips, aggregates) = await LoadTodayTripDataAsync(day);
        var cutoff = DateTime.UtcNow.AddMinutes(-LiveWindowMinutes);

        var buses = await _db.Buses.OrderBy(b => b.VehicleNumber).ToListAsync();

        var result = buses.Select(b =>
        {
            var trips = todayTrips.Where(t => t.BusId == b.Id)
                .Select(t => BuildTripInfo(t, aggregates, cutoff))
                .ToList();
            return new BusListItemResponse(
                b.Id, b.VehicleNumber, b.SeatCapacity, b.Status,
                ComputeDisplayStatus(b.Status, trips), trips);
        });

        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<BusDetailResponse>> GetById(int id)
    {
        var bus = await _db.Buses.FindAsync(id);
        if (bus is null) return NotFound();

        var day = DateOnly.FromDateTime(DateTime.Now);
        var (todayTrips, aggregates) = await LoadTodayTripDataAsync(day);
        var cutoff = DateTime.UtcNow.AddMinutes(-LiveWindowMinutes);

        var trips = todayTrips.Where(t => t.BusId == bus.Id)
            .Select(t => BuildTripInfo(t, aggregates, cutoff))
            .ToList();

        return Ok(new BusDetailResponse(
            bus.Id, bus.VehicleNumber, bus.SeatCapacity, bus.Status,
            ComputeDisplayStatus(bus.Status, trips),
            PickCurrentTrip(trips), trips));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<BusResponse>> Create([FromBody] CreateBusRequest request)
    {
        if (request.SeatCapacity <= 0)
            return BadRequest("SeatCapacity must be greater than zero.");
        if (string.IsNullOrWhiteSpace(request.VehicleNumber))
            return BadRequest("VehicleNumber is required.");

        var bus = new Bus
        {
            VehicleNumber = request.VehicleNumber.Trim(),
            SeatCapacity = request.SeatCapacity,
            Status = BusStatus.Active
        };

        _db.Buses.Add(bus);
        await _db.SaveChangesAsync();

        return Ok(new BusResponse(bus.Id, bus.VehicleNumber, bus.SeatCapacity, bus.Status));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<BusResponse>> Update(int id, [FromBody] UpdateBusRequest request)
    {
        if (request.SeatCapacity <= 0)
            return BadRequest("SeatCapacity must be greater than zero.");
        if (string.IsNullOrWhiteSpace(request.VehicleNumber))
            return BadRequest("VehicleNumber is required.");

        var bus = await _db.Buses.FindAsync(id);
        if (bus is null) return NotFound();

        bus.VehicleNumber = request.VehicleNumber.Trim();
        bus.SeatCapacity = request.SeatCapacity;
        await _db.SaveChangesAsync();

        return Ok(new BusResponse(bus.Id, bus.VehicleNumber, bus.SeatCapacity, bus.Status));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<BusResponse>> UpdateStatus(int id, [FromBody] UpdateBusStatusRequest request)
    {
        var bus = await _db.Buses.FindAsync(id);
        if (bus is null) return NotFound();

        bus.Status = request.Status;
        await _db.SaveChangesAsync();

        return Ok(new BusResponse(bus.Id, bus.VehicleNumber, bus.SeatCapacity, bus.Status));
    }
}

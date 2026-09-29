using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = "Admin")]
public class DashboardController : ControllerBase
{
    // A started trip is "Live" if its last scan is newer than this; older
    // than this (but still started, not ended) it's "Idle". Based on the
    // real route taking ~20 minutes end to end.
    private const int LiveWindowMinutes = 15;

    private readonly AppDbContext _db;
    public DashboardController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<DashboardSummaryResponse>> GetSummary([FromQuery] DateOnly? date)
    {
        var day = date ?? DateOnly.FromDateTime(DateTime.Now);

        var counts = await _db.BoardingEvents
            .Where(b => b.Date == day)
            .GroupBy(b => b.Result)
            .Select(g => new { Result = g.Key, Count = g.Count() })
            .ToListAsync();

        int CountOf(BoardingResult r) => counts.FirstOrDefault(c => c.Result == r)?.Count ?? 0;

        // "Active" now means genuinely started and not yet ended — precise
        // now that Trip has StartedAt/EndedAt, instead of the old proxy
        // (whether any scan happened on the trip today).
        var activeTrips = await _db.Trips
            .CountAsync(t => t.Date == day && t.StartedAt != null && t.EndedAt == null);

        var failedScans = await _db.ScanAttempts.CountAsync(a => a.Date == day);

        var allowed = CountOf(BoardingResult.Allowed);
        var notAllowed = CountOf(BoardingResult.Denied);
        var overrides = CountOf(BoardingResult.OverrideAllowed);

        return Ok(new DashboardSummaryResponse(
            day,
            activeTrips,
            allowed + notAllowed + overrides,
            allowed,
            notAllowed,
            overrides,
            notAllowed + failedScans));
    }

    [HttpGet("live")]
    public async Task<ActionResult<IEnumerable<LiveTripResponse>>> GetLive(
        [FromQuery] DateOnly? date,
        [FromQuery] bool includeNotStarted = false)
    {
        var day = date ?? DateOnly.FromDateTime(DateTime.Now);

        var stats = await _db.BoardingEvents
            .Where(b => b.Date == day && b.TripId != null)
            .GroupBy(b => b.TripId)
            .Select(g => new
            {
                TripId = g.Key,
                Processed = g.Count(),
                Allowed = g.Count(b => b.Result == BoardingResult.Allowed),
                NotAllowed = g.Count(b => b.Result == BoardingResult.Denied),
                Overrides = g.Count(b => b.Result == BoardingResult.OverrideAllowed),
                LastScan = g.Max(b => b.CreatedAt)
            })
            .ToListAsync();

        var statsByTrip = stats.ToDictionary(s => s.TripId!.Value);

        var trips = await _db.Trips
            .Where(t => t.Date == day)
            .Select(t => new
            {
                t.Id,
                RouteName = t.Route!.Name,
                t.TripType,
                BusVehicleNumber = t.Bus != null ? t.Bus.VehicleNumber : null,
                DriverName = t.Driver != null ? t.Driver.Name : null,
                SupervisorName = t.Supervisor != null ? t.Supervisor.Name : null,
                t.StartedAt,
                t.EndedAt
            })
            .ToListAsync();

        var cutoff = DateTime.UtcNow.AddMinutes(-LiveWindowMinutes);

        var result = trips
            .Select(t =>
            {
                statsByTrip.TryGetValue(t.Id, out var s);

                string status;
                if (t.EndedAt is not null) status = "Completed";
                else if (t.StartedAt is null) status = "NotStarted";
                else status = (s is not null && s.LastScan >= cutoff) ? "Live" : "Idle";

                return new LiveTripResponse(
                    t.Id, t.RouteName, t.TripType,
                    t.BusVehicleNumber, t.DriverName, t.SupervisorName,
                    t.StartedAt,
                    s?.Processed ?? 0, s?.Allowed ?? 0, s?.NotAllowed ?? 0, s?.Overrides ?? 0,
                    s?.LastScan, status);
            })
            .Where(r => includeNotStarted || r.Status != "NotStarted")
            .OrderBy(r => r.Status switch { "Live" => 0, "Idle" => 1, "NotStarted" => 2, _ => 3 })
            .ThenByDescending(r => r.LastScanAtUtc)
            .ToList();

        return Ok(result);
    }

    // Chronological feed of real boarding outcomes (Allowed/Denied/Override)
    // for known students. Unrecognized QR / inactive-student / bad-trip
    // scans are deliberately excluded — they already surface under
    // Attention Required via /api/exceptions, and mixing them in here
    // would duplicate the same event under two different labels.
    [HttpGet("recent-activity")]
    public async Task<ActionResult<IEnumerable<RecentActivityItem>>> GetRecentActivity(
        [FromQuery] DateOnly? date,
        [FromQuery] int limit = 20)
    {
        var day = date ?? DateOnly.FromDateTime(DateTime.Now);
        limit = Math.Clamp(limit, 1, 100);

        var events = await _db.BoardingEvents
            .Where(b => b.Date == day)
            .OrderByDescending(b => b.CreatedAt)
            .Take(limit)
            .Select(b => new
            {
                b.Id,
                StudentName = b.Student!.FullName,
                StudentCode = b.Student.StudentCode,
                b.CreatedAt,
                b.Result,
                b.OverrideReason,
                RouteName = b.Trip != null ? b.Trip.Route!.Name : null,
                b.TripType
            })
            .ToListAsync();

        var items = events.Select(e => new RecentActivityItem(
            e.Id, e.StudentName, e.StudentCode, e.CreatedAt,
            e.Result.ToString(), ReasonFor(e.Result, e.OverrideReason),
            e.RouteName, e.TripType));

        return Ok(items);
    }

    private static string ReasonFor(BoardingResult result, string? overrideReason) => result switch
    {
        BoardingResult.Allowed => "Matches expected boarding",
        BoardingResult.Denied => "No morning boarding found on this route today",
        BoardingResult.OverrideAllowed => overrideReason ?? "Manual override",
        _ => ""
    };
}

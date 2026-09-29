using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/exceptions")]
[Authorize(Roles = "Admin")]
public class ExceptionsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ExceptionsController(AppDbContext db) => _db = db;

    // kind = Denied | InvalidQr | StudentInactive | InvalidTrip (optional)
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ExceptionListItem>>> List(
        [FromQuery] DateOnly? date,
        [FromQuery] string? kind,
        [FromQuery] int limit = 100)
    {
        var day = date ?? DateOnly.FromDateTime(DateTime.Now);
        limit = Math.Clamp(limit, 1, 500);

        var wantDenied = true;
        var wantScans = true;
        ScanFailureReason? reasonFilter = null;

        if (!string.IsNullOrWhiteSpace(kind))
        {
            if (kind.Equals("Denied", StringComparison.OrdinalIgnoreCase))
            {
                wantScans = false;
            }
            else if (Enum.TryParse<ScanFailureReason>(kind, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
            {
                wantDenied = false;
                reasonFilter = parsed;
            }
            else
            {
                return BadRequest("kind must be one of: Denied, InvalidQr, StudentInactive, InvalidTrip.");
            }
        }

        var items = new List<ExceptionListItem>();

        if (wantDenied)
        {
            var denied = await _db.BoardingEvents
                .Where(b => b.Date == day && b.Result == BoardingResult.Denied)
                .OrderByDescending(b => b.CreatedAt)
                .Take(limit)
                .Select(b => new
                {
                    b.Id,
                    StudentName = b.Student!.FullName,
                    StudentCode = b.Student.StudentCode,
                    RouteName = b.Trip != null ? b.Trip.Route!.Name : null,
                    b.TripType,
                    SupervisorName = b.Supervisor!.Name,
                    b.CreatedAt
                })
                .ToListAsync();

            items.AddRange(denied.Select(d => new ExceptionListItem(
                $"boarding-{d.Id}", "Denied", "Boarding denied",
                d.StudentName, d.StudentCode, d.RouteName, d.TripType,
                d.SupervisorName, d.CreatedAt)));
        }

        if (wantScans)
        {
            var scansQuery = _db.ScanAttempts.Where(a => a.Date == day);
            if (reasonFilter is not null)
            {
                var reason = reasonFilter.Value;
                scansQuery = scansQuery.Where(a => a.Reason == reason);
            }

            var scans = await scansQuery
                .OrderByDescending(a => a.CreatedAt)
                .Take(limit)
                .Select(a => new
                {
                    a.Id,
                    a.Reason,
                    StudentName = a.Student != null ? a.Student.FullName : null,
                    StudentCode = a.Student != null ? a.Student.StudentCode : null,
                    SupervisorName = a.Supervisor != null ? a.Supervisor.Name : null,
                    a.CreatedAt
                })
                .ToListAsync();

            items.AddRange(scans.Select(a => new ExceptionListItem(
                $"scan-{a.Id}", a.Reason.ToString(), TitleFor(a.Reason),
                a.StudentName, a.StudentCode, null, null,
                a.SupervisorName, a.CreatedAt)));
        }

        return Ok(items.OrderByDescending(i => i.CreatedAtUtc).Take(limit));
    }

    // key = "boarding-{id}" or "scan-{id}", as returned by the list endpoint.
    [HttpGet("{key}")]
    public async Task<ActionResult<ExceptionDetailResponse>> GetByKey(string key)
    {
        var parts = key.Split('-', 2);
        if (parts.Length != 2 || !int.TryParse(parts[1], out var id))
            return BadRequest("Invalid exception key.");

        if (parts[0] == "boarding")
        {
            var b = await _db.BoardingEvents
                .Where(x => x.Id == id && x.Result == BoardingResult.Denied)
                .Select(x => new
                {
                    x.Id, x.Date, x.Time, x.CreatedAt, x.TripType, x.TripId,
                    x.StudentId,
                    StudentName = x.Student!.FullName,
                    StudentCode = x.Student.StudentCode,
                    Grade = x.Student.Grade,
                    Class = x.Student.Class,
                    RouteName = x.Trip != null ? x.Trip.Route!.Name : null,
                    x.SupervisorId,
                    SupervisorName = x.Supervisor!.Name
                })
                .FirstOrDefaultAsync();

            if (b is null)
                return NotFound("Denied boarding event not found (it may have been overridden).");

            return Ok(new ExceptionDetailResponse(
                Key: key, Kind: "Denied", Title: "Boarding denied",
                Message: "No matching morning boarding was found for this student on this route today.",
                Date: b.Date, Time: b.Time, CreatedAtUtc: b.CreatedAt,
                StudentId: b.StudentId, StudentName: b.StudentName, StudentCode: b.StudentCode,
                Grade: b.Grade, Class: b.Class,
                TripId: b.TripId, RouteName: b.RouteName, TripType: b.TripType,
                SupervisorId: b.SupervisorId, SupervisorName: b.SupervisorName,
                BoardingEventId: b.Id, QrTokenHash: null));
        }

        if (parts[0] == "scan")
        {
            var a = await _db.ScanAttempts
                .Where(x => x.Id == id)
                .Select(x => new
                {
                    x.Id, x.Reason, x.Date, x.Time, x.CreatedAt, x.QrTokenHash, x.TripId, x.StudentId,
                    StudentName = x.Student != null ? x.Student.FullName : null,
                    StudentCode = x.Student != null ? x.Student.StudentCode : null,
                    Grade = x.Student != null ? x.Student.Grade : null,
                    Class = x.Student != null ? x.Student.Class : null,
                    x.SupervisorId,
                    SupervisorName = x.Supervisor != null ? x.Supervisor.Name : null
                })
                .FirstOrDefaultAsync();

            if (a is null) return NotFound("Scan attempt not found.");

            string? routeName = null;
            TripType? tripType = null;
            if (a.TripId is int tripId)
            {
                var t = await _db.Trips
                    .Where(x => x.Id == tripId)
                    .Select(x => new { RouteName = x.Route!.Name, x.TripType })
                    .FirstOrDefaultAsync();
                routeName = t?.RouteName;
                tripType = t?.TripType;
            }

            return Ok(new ExceptionDetailResponse(
                Key: key, Kind: a.Reason.ToString(), Title: TitleFor(a.Reason),
                Message: MessageFor(a.Reason),
                Date: a.Date, Time: a.Time, CreatedAtUtc: a.CreatedAt,
                StudentId: a.StudentId, StudentName: a.StudentName, StudentCode: a.StudentCode,
                Grade: a.Grade, Class: a.Class,
                TripId: a.TripId, RouteName: routeName, TripType: tripType,
                SupervisorId: a.SupervisorId, SupervisorName: a.SupervisorName,
                BoardingEventId: null, QrTokenHash: a.QrTokenHash));
        }

        return BadRequest("Invalid exception key.");
    }

    private static string TitleFor(ScanFailureReason reason) => reason switch
    {
        ScanFailureReason.InvalidQr => "QR code not recognized",
        ScanFailureReason.StudentInactive => "Inactive student scanned",
        ScanFailureReason.InvalidTrip => "Scan sent for a trip that does not exist",
        _ => "Scan failed"
    };

    private static string MessageFor(ScanFailureReason reason) => reason switch
    {
        ScanFailureReason.InvalidQr => "The scanned QR token does not match any student.",
        ScanFailureReason.StudentInactive => "The QR token belongs to a student who is marked inactive.",
        ScanFailureReason.InvalidTrip => "The supervisor's app sent a TripId that does not exist.",
        _ => "The scan could not be processed."
    };
}

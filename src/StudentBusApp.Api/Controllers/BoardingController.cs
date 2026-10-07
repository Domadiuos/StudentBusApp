using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/boarding")]
[Authorize]
public class BoardingController : ControllerBase
{
    private readonly AppDbContext _db;
    public BoardingController(AppDbContext db) => _db = db;

    [HttpPost("scan")]
    public async Task<ActionResult<ScanResponse>> Scan([FromBody] ScanRequest request)
    {
        var student = await _db.Students.FirstOrDefaultAsync(s => s.QrToken == request.QrToken && s.Active);
        if (student is null)
        {
            var inactiveId = await _db.Students
                .Where(s => s.QrToken == request.QrToken)
                .Select(s => (int?)s.Id)
                .FirstOrDefaultAsync();

            await LogScanAttemptAsync(
                inactiveId is null ? ScanFailureReason.InvalidQr : ScanFailureReason.StudentInactive,
                request.QrToken, request.TripId, inactiveId);

            return NotFound("QR token not recognized, or student is inactive.");
        }

        var trip = await _db.Trips.Include(t => t.Route).FirstOrDefaultAsync(t => t.Id == request.TripId);
        if (trip is null)
        {
            await LogScanAttemptAsync(ScanFailureReason.InvalidTrip, request.QrToken, request.TripId, student.Id);
            return BadRequest("TripId does not exist.");
        }

        var supervisorId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // A trip the supervisor already ended must not accept new scans.
        if (trip.EndedAt is not null)
            return BadRequest(new { code = "TripEnded", message = "This trip has already ended." });

        // Duplicate-scan guard: one boarding event per student per trip-type per day.
        // Returns the same structured ScanResponse shape as every other
        // response (not a plain-text message), so clients can parse it
        // consistently instead of pattern-matching on message text.
        var existingEvent = await _db.BoardingEvents
            .FirstOrDefaultAsync(b => b.StudentId == student.Id && b.Date == trip.Date && b.TripType == trip.TripType);
        if (existingEvent is not null)
        {
            var duplicateMessage = $"{student.FullName} already has a {trip.TripType} boarding event recorded today.";
            return Conflict(new ScanResponse(
                existingEvent.Id, student.Id, student.FullName, student.StudentCode,
                existingEvent.TripType, existingEvent.Result, duplicateMessage));
        }

        var now = TimeOnly.FromDateTime(DateTime.Now);
        BoardingEvent boardingEvent;
        string? otherRouteName = null; // morning route, when it differs from this trip's route

        if (trip.TripType == TripType.Morning)
        {
            boardingEvent = new BoardingEvent
            {
                StudentId = student.Id,
                Date = trip.Date,
                Time = now,
                TripType = TripType.Morning,
                Result = BoardingResult.Allowed,
                SupervisorId = supervisorId,
                TripId = trip.Id
            };
        }
        else // Afternoon
        {
            // Route-level check: the student must have a valid Morning
            // boarding event today on a trip belonging to the SAME route as
            // this afternoon trip — not merely "boarded some bus today".
            var morningRoutes = await _db.BoardingEvents
                .Where(b =>
                    b.StudentId == student.Id &&
                    b.Date == trip.Date &&
                    b.TripType == TripType.Morning &&
                    (b.Result == BoardingResult.Allowed || b.Result == BoardingResult.OverrideAllowed) &&
                    b.Trip != null)
                .Select(b => new { b.Trip!.RouteId, RouteName = b.Trip.Route!.Name })
                .ToListAsync();

            var hasMatchingMorningBoarding = morningRoutes.Any(m => m.RouteId == trip.RouteId);
            if (!hasMatchingMorningBoarding && morningRoutes.Count > 0)
                otherRouteName = morningRoutes[0].RouteName;

            boardingEvent = new BoardingEvent
            {
                StudentId = student.Id,
                Date = trip.Date,
                Time = now,
                TripType = TripType.Afternoon,
                Result = (hasMatchingMorningBoarding || otherRouteName is not null) ? BoardingResult.Allowed : BoardingResult.Denied,
                SupervisorId = supervisorId,
                TripId = trip.Id
            };
        }

        _db.BoardingEvents.Add(boardingEvent);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            var existing = await _db.BoardingEvents
                .FirstOrDefaultAsync(b => b.StudentId == student.Id && b.Date == trip.Date && b.TripType == trip.TripType);

            if (existing is null) throw;

            var duplicateMessage = $"{student.FullName} already has a {trip.TripType} boarding event recorded today.";
            return Conflict(new ScanResponse(
                existing.Id, student.Id, student.FullName, student.StudentCode,
                existing.TripType, existing.Result, duplicateMessage));
        }

        var message = boardingEvent.Result switch
        {
            BoardingResult.Allowed when trip.TripType == TripType.Morning
                => $"Morning boarding recorded on route {trip.Route!.Name}.",
            BoardingResult.Allowed
                => otherRouteName is not null
                    ? $"Boarded this morning on route {otherRouteName}, not {trip.Route!.Name}."
                    : $"Allowed — matches this morning's boarding on route {trip.Route!.Name}.",
            BoardingResult.Denied
                => "DENIED — no morning boarding found today. Allow manually only if there is room on the bus.",
            _ => "Recorded."
        };

        return Ok(new ScanResponse(
            boardingEvent.Id, student.Id, student.FullName, student.StudentCode,
            boardingEvent.TripType, boardingEvent.Result, message, otherRouteName));
    }

    // Records a scan that never became a BoardingEvent so it can show up under
    // "Attention Required". Best-effort: failing to log must never change the
    // scan's own response.
    private async Task LogScanAttemptAsync(ScanFailureReason reason, string? qrToken, int tripId, int? studentId)
    {
        try
        {
            int? supervisorId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var sid) ? sid : null;

            string? tokenHash = null;
            if (!string.IsNullOrEmpty(qrToken))
            {
                var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(qrToken));
                tokenHash = Convert.ToHexString(bytes)[..12];
            }

            var local = DateTime.Now;
            _db.ScanAttempts.Add(new ScanAttempt
            {
                Reason = reason,
                QrTokenHash = tokenHash,
                StudentId = studentId,
                TripId = tripId,
                SupervisorId = supervisorId,
                Date = DateOnly.FromDateTime(local),
                Time = TimeOnly.FromDateTime(local)
            });
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            HttpContext.RequestServices.GetService<ILogger<BoardingController>>()
                ?.LogError(ex, "Failed to record scan attempt ({Reason})", reason);
        }
    }

    // Supervisor manually allows a student through after a Denied result.
    // Always requires a reason and always leaves an audit trail.
    [HttpPost("override")]
    public async Task<ActionResult<ScanResponse>> Override([FromBody] OverrideRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest("Reason is required for a manual override.");

        var boardingEvent = await _db.BoardingEvents
            .Include(b => b.Student)
            .FirstOrDefaultAsync(b => b.Id == request.BoardingEventId);

        if (boardingEvent is null) return NotFound("Boarding event not found.");
        if (boardingEvent.Result != BoardingResult.Denied)
            return BadRequest($"Only a Denied boarding event can be overridden (current result: {boardingEvent.Result}).");

        var supervisorId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        boardingEvent.Result = BoardingResult.OverrideAllowed;
        boardingEvent.OverrideReason = request.Reason.Trim();

        _db.AuditLogs.Add(new AuditLog
        {
            SupervisorId = supervisorId,
            Action = "BoardingOverride",
            Details = $"BoardingEventId={boardingEvent.Id}, StudentId={boardingEvent.StudentId}, " +
                      $"Date={boardingEvent.Date}, TripType={boardingEvent.TripType}, Reason=\"{boardingEvent.OverrideReason}\""
        });

        await _db.SaveChangesAsync();

        return Ok(new ScanResponse(
            boardingEvent.Id, boardingEvent.StudentId, boardingEvent.Student!.FullName, boardingEvent.Student.StudentCode,
            boardingEvent.TripType, boardingEvent.Result,
            "Overridden by supervisor — student allowed through. Logged to audit trail."));
    }
}

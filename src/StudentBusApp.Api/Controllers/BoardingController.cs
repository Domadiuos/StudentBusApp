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
        if (student is null) return NotFound("QR token not recognized, or student is inactive.");

        var trip = await _db.Trips.Include(t => t.Route).FirstOrDefaultAsync(t => t.Id == request.TripId);
        if (trip is null) return BadRequest("TripId does not exist.");

        var supervisorId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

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
            var hasMatchingMorningBoarding = await _db.BoardingEvents
                .Include(b => b.Trip)
                .AnyAsync(b =>
                    b.StudentId == student.Id &&
                    b.Date == trip.Date &&
                    b.TripType == TripType.Morning &&
                    (b.Result == BoardingResult.Allowed || b.Result == BoardingResult.OverrideAllowed) &&
                    b.Trip != null && b.Trip.RouteId == trip.RouteId);

            boardingEvent = new BoardingEvent
            {
                StudentId = student.Id,
                Date = trip.Date,
                Time = now,
                TripType = TripType.Afternoon,
                Result = hasMatchingMorningBoarding ? BoardingResult.Allowed : BoardingResult.Denied,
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
                => $"Allowed — matches this morning's boarding on route {trip.Route!.Name}.",
            BoardingResult.Denied
                => $"DENIED — no morning boarding found on route {trip.Route!.Name} today. Supervisor must decide: send back to correct bus, or override.",
            _ => "Recorded."
        };

        return Ok(new ScanResponse(
            boardingEvent.Id, student.Id, student.FullName, student.StudentCode,
            boardingEvent.TripType, boardingEvent.Result, message));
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

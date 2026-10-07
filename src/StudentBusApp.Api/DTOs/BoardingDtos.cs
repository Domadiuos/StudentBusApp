using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.DTOs;

public record ScanRequest(string QrToken, int TripId);

public record ScanResponse(
    int BoardingEventId,
    int StudentId,
    string StudentFullName,
    string StudentCode,
    TripType TripType,
    BoardingResult Result,
    string Message,
    string? MorningRouteName = null
);

// Used only when Result was Denied and the supervisor decides to let the
// student through anyway. Reason is mandatory — this is a deliberate,
// accountable decision, not a silent bypass.
public record OverrideRequest(int BoardingEventId, string Reason);

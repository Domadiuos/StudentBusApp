using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.DTOs;

public record ScanRequest(string QrToken, int TripId, int SupervisorId);

public record ScanResponse(
    int BoardingEventId,
    int StudentId,
    string StudentFullName,
    string StudentCode,
    TripType TripType,
    BoardingResult Result,
    string Message
);

// Used only when Result was Denied and the supervisor decides to let the
// student through anyway. Reason is mandatory — this is a deliberate,
// accountable decision, not a silent bypass.
public record OverrideRequest(int BoardingEventId, int SupervisorId, string Reason);

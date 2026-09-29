namespace StudentBusApp.Api.Models;

public enum ScanFailureReason
{
    InvalidQr = 1,
    StudentInactive = 2,
    InvalidTrip = 3
}

// One row per scan that never became a BoardingEvent (unknown QR, inactive
// student, bad trip id), so it can appear under "Attention Required".
public class ScanAttempt
{
    public int Id { get; set; }
    public ScanFailureReason Reason { get; set; }

    // First 12 hex chars of SHA-256(qrToken). Never the raw token.
    public string? QrTokenHash { get; set; }

    public int? StudentId { get; set; }
    public Student? Student { get; set; }

    // Raw value from the request. Deliberately not a FK (it may not exist).
    public int? TripId { get; set; }

    public int? SupervisorId { get; set; }
    public Supervisor? Supervisor { get; set; }

    public DateOnly Date { get; set; }
    public TimeOnly Time { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

namespace StudentBusApp.Api.Models;

public class BoardingEvent
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    public DateOnly Date { get; set; }
    public TimeOnly Time { get; set; }
    public TripType TripType { get; set; }
    public BoardingResult Result { get; set; }

    public int SupervisorId { get; set; }
    public Supervisor? Supervisor { get; set; }

    // Not enforced by the current business rule (open question: date-level vs
    // route-level verification for Afternoon boarding). Kept nullable so the
    // rule can be tightened later without a migration.
    public int? TripId { get; set; }
    public Trip? Trip { get; set; }

    // Required and non-empty only when Result == OverrideAllowed.
    public string? OverrideReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

namespace StudentBusApp.Api.Models;

public class Trip
{
    public int Id { get; set; }
    public int RouteId { get; set; }
    public Route? Route { get; set; }

    public int? BusId { get; set; }
    public Bus? Bus { get; set; }

    public int? DriverId { get; set; }
    public Driver? Driver { get; set; }

    public int? SupervisorId { get; set; }
    public Supervisor? Supervisor { get; set; }

    public TripType TripType { get; set; }
    public DateOnly Date { get; set; }

    // Set once, only by the supervisor's own "Start Scanning" / "End Trip"
    // actions in the field app — never inferred from scan activity.
    public DateTime? StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
}

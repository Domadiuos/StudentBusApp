namespace StudentBusApp.Api.Models;

public class AuditLog
{
    public int Id { get; set; }
    public int? SupervisorId { get; set; }
    public Supervisor? Supervisor { get; set; }

    public string Action { get; set; } = string.Empty; // e.g. "BoardingOverride", "BoardingEventManualEdit"
    public string Details { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

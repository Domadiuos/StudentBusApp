namespace StudentBusApp.Api.Models;

public class Session
{
    public int Id { get; set; }
    public int SupervisorId { get; set; }
    public Supervisor? Supervisor { get; set; }
    public string Token { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

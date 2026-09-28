namespace StudentBusApp.Api.Models;

public enum SupervisorRole
{
    Supervisor,
    Admin
}

public class Supervisor
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
    public SupervisorRole Role { get; set; } = SupervisorRole.Supervisor;

    public ICollection<BoardingEvent> BoardingEvents { get; set; } = new List<BoardingEvent>();
}

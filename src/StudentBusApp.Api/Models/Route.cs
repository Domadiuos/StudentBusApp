namespace StudentBusApp.Api.Models;

public class Route
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool Active { get; set; } = true;

    public ICollection<Trip> Trips { get; set; } = new List<Trip>();
}

namespace StudentBusApp.Api.Models;

public class Bus
{
    public int Id { get; set; }
    public string VehicleNumber { get; set; } = string.Empty;
    public int SeatCapacity { get; set; }
    public BusStatus Status { get; set; } = BusStatus.Active;
}

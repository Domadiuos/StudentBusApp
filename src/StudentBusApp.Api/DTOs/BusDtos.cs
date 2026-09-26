using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.DTOs;

public record CreateBusRequest(string VehicleNumber, int SeatCapacity);
public record BusResponse(int Id, string VehicleNumber, int SeatCapacity, BusStatus Status);
public record UpdateBusStatusRequest(BusStatus Status);

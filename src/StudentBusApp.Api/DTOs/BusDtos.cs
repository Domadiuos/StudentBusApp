using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.DTOs;

public record CreateBusRequest(string VehicleNumber, int SeatCapacity);
public record UpdateBusRequest(string VehicleNumber, int SeatCapacity);
public record BusResponse(int Id, string VehicleNumber, int SeatCapacity, BusStatus Status);
public record UpdateBusStatusRequest(BusStatus Status);

// One of the bus's trips today. Status mirrors DashboardController's
// Live/Idle/NotStarted/Completed logic, computed per trip.
public record BusTripInfo(
    int TripId, int RouteId, string RouteName, TripType TripType,
    string? DriverName, string? SupervisorName,
    DateTime? StartedAtUtc, DateTime? EndedAtUtc,
    int Processed, int Allowed, int NotAllowed, int Overrides,
    string Status);

// DisplayStatus is derived, never stored: Maintenance/Inactive come straight
// from BusStatus; an Active bus shows "OnTrip" if any of today's trips is
// Live or Idle, otherwise "Available".
public record BusListItemResponse(
    int Id, string VehicleNumber, int SeatCapacity,
    BusStatus Status, string DisplayStatus,
    List<BusTripInfo> TodayTrips);

public record BusDetailResponse(
    int Id, string VehicleNumber, int SeatCapacity,
    BusStatus Status, string DisplayStatus,
    BusTripInfo? CurrentTrip,
    List<BusTripInfo> TodayTrips);

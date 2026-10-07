using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.DTOs;

public record CreateTripRequest(int RouteId, TripType TripType, DateOnly Date, int? BusId, int? DriverId);

public record TripResponse(int Id, int RouteId, string RouteName, TripType TripType, DateOnly Date, int? BusId, int? DriverId, int? SupervisorId);

// Trip boarding summary, computed from the database at request time —
// accurate even if the supervisor's client reloads mid-trip.
public record TripSummaryResponse(int TripId, int Processed, int Allowed, int OverrideAllowed, int Denied);

public record TripDetailResponse(
    int Id, int RouteId, string RouteName, TripType TripType, DateOnly Date,
    int? BusId, string? BusVehicleNumber,
    int? DriverId, string? DriverName,
    int? SupervisorId, string? SupervisorName,
    int Processed, int Allowed, int OverrideAllowed, int Denied,
    DateTime? StartedAt, DateTime? EndedAt,
    string Status);

// Returned by /start and /end — just enough to confirm the new lifecycle state.
public record TripLifecycleResponse(int TripId, DateTime? StartedAt, DateTime? EndedAt);

// Admin edit of an existing trip's bus/driver. Null clears the assignment.
public record UpdateTripAssignmentRequest(int? BusId, int? DriverId);

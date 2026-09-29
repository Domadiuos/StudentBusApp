namespace StudentBusApp.Api.DTOs;

public record CreateRouteRequest(string Name, string? Description);
public record UpdateRouteRequest(string Name, string? Description);
public record RouteResponse(int Id, string Name, string? Description, bool Active);

// Status: "NotScheduled" (no trip of this type exists for the route today),
// "NotStarted", "Live", "Idle", or "Completed" — mirrors DashboardController's
// trip-status logic, computed per route/trip-type instead of per trip.
public record RouteTripInfo(
    int? TripId,
    string? BusVehicleNumber,
    string? SupervisorName,
    string Status);

public record RouteListItemResponse(
    int Id, string Name, string? Description, bool Active,
    RouteTripInfo MorningTrip, RouteTripInfo AfternoonTrip);

public record RouteDetailResponse(
    int Id, string Name, string? Description, bool Active,
    RouteTripInfo MorningTrip, RouteTripInfo AfternoonTrip);

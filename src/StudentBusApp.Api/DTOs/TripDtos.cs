using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.DTOs;

public record CreateTripRequest(int RouteId, TripType TripType, DateOnly Date, int? BusId, int? DriverId, int? SupervisorId);

public record TripResponse(int Id, int RouteId, string RouteName, TripType TripType, DateOnly Date, int? BusId, int? DriverId, int? SupervisorId);

namespace StudentBusApp.Api.DTOs;

public record CreateRouteRequest(string Name, string? Description);
public record RouteResponse(int Id, string Name, string? Description, bool Active);

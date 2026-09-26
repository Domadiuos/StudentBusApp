namespace StudentBusApp.Api.DTOs;

public record CreateDriverRequest(string Name, string Phone);
public record DriverResponse(int Id, string Name, string Phone, bool Active);

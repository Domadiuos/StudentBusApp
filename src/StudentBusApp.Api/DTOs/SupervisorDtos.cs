namespace StudentBusApp.Api.DTOs;

public record CreateSupervisorRequest(string Name, string Phone, string Username, string Password);
public record LoginRequest(string Username, string Password);
public record SupervisorResponse(int Id, string Name, string Phone, string Username, bool Active, string Role);
public record LoginResponse(string Token, SupervisorResponse Supervisor);
public record UpdateSupervisorRequest(string Name, string Phone);
public record ChangePasswordRequest(string? OldPassword, string NewPassword);

using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.DTOs;

public record DashboardSummaryResponse(
    DateOnly Date,
    int ActiveTrips,
    int Processed,
    int Allowed,
    int NotAllowed,
    int Overrides,
    int AttentionRequired);

public record LiveTripResponse(
    int TripId,
    string RouteName,
    TripType TripType,
    string? BusVehicleNumber,
    string? DriverName,
    string? SupervisorName,
    DateTime? StartedAtUtc,
    int Processed,
    int Allowed,
    int NotAllowed,
    int Overrides,
    DateTime? LastScanAtUtc,
    string Status);

public record ExceptionListItem(
    string Key,
    string Kind,
    string Title,
    string? StudentName,
    string? StudentCode,
    string? RouteName,
    TripType? TripType,
    string? SupervisorName,
    DateTime CreatedAtUtc);

public record ExceptionDetailResponse(
    string Key,
    string Kind,
    string Title,
    string Message,
    DateOnly Date,
    TimeOnly Time,
    DateTime CreatedAtUtc,
    int? StudentId,
    string? StudentName,
    string? StudentCode,
    string? Grade,
    string? Class,
    int? TripId,
    string? RouteName,
    TripType? TripType,
    int? SupervisorId,
    string? SupervisorName,
    int? BoardingEventId,
    string? QrTokenHash);

// One row in Live Operations' "Recent Boarding Activity" table. Scoped to
// BoardingEvents only (known students) — unrecognized/failed scans stay
// in Attention Required, not duplicated here.
public record RecentActivityItem(
    int BoardingEventId,
    string StudentName,
    string StudentCode,
    DateTime CreatedAtUtc,
    string Result,
    string Reason,
    string? RouteName,
    TripType? TripType);

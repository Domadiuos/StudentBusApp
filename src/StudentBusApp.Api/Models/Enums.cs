namespace StudentBusApp.Api.Models;

public enum TripType
{
    Morning = 1,
    Afternoon = 2
}

public enum BoardingResult
{
    Allowed = 1,
    Denied = 2,
    OverrideAllowed = 3 // manual supervisor override, always logged to AuditLog
}

public enum BusStatus
{
    Active = 1,
    Maintenance = 2,
    Inactive = 3
}

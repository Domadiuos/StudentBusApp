namespace StudentBusApp.Api.Models;

// Single source of truth for a trip's lifecycle status, so every endpoint
// and page reports the same word for the same trip.
public static class TripStatus
{
    public const int LiveWindowMinutes = 15;

    public static string Compute(DateTime? startedAt, DateTime? endedAt,
                                 DateTime? lastScan, DateTime nowUtc)
    {
        if (endedAt is not null) return "Completed";
        if (startedAt is null) return "NotStarted";

        // Last activity = last scan, or the start time if nothing was scanned yet.
        var lastActivity = lastScan ?? startedAt.Value;
        return lastActivity >= nowUtc.AddMinutes(-LiveWindowMinutes) ? "Live" : "Idle";
    }
}

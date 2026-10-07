using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using StudentBusApp.Api.Data;

namespace StudentBusApp.Api.Services;

// Closes trips the supervisor forgot to end: started, never ended, and no
// activity (last scan, or the start time if nothing was scanned) for
// MaxInactivity. Runs in the background every CheckEvery.
public class StaleTripCloser : BackgroundService
{
    private static readonly TimeSpan MaxInactivity = TimeSpan.FromHours(2);
    private static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<StaleTripCloser> _log;

    public StaleTripCloser(IServiceScopeFactory scopes, ILogger<StaleTripCloser> log)
    {
        _scopes = scopes;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await CloseStaleTripsAsync(ct); }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { _log.LogError(ex, "StaleTripCloser run failed"); }

            try { await Task.Delay(CheckEvery, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task CloseStaleTripsAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTime.UtcNow;
        var cutoff = now - MaxInactivity;

        // Cheap pre-filter: only trips that started before the cutoff can be stale.
        var open = await db.Trips
            .Where(t => t.StartedAt != null && t.EndedAt == null && t.StartedAt < cutoff)
            .ToListAsync(ct);
        if (open.Count == 0) return;

        var ids = open.Select(t => (int?)t.Id).ToList();
        var lastScans = await db.BoardingEvents
            .Where(b => ids.Contains(b.TripId))
            .GroupBy(b => b.TripId)
            .Select(g => new { TripId = g.Key, Last = g.Max(b => b.CreatedAt) })
            .ToListAsync(ct);
        var lastByTrip = lastScans.ToDictionary(x => x.TripId!.Value, x => x.Last);

        var closed = 0;
        foreach (var t in open)
        {
            var lastActivity = lastByTrip.TryGetValue(t.Id, out var ls) && ls > t.StartedAt!.Value
                ? ls : t.StartedAt!.Value;
            if (lastActivity < cutoff)
            {
                t.EndedAt = now;
                closed++;
            }
        }

        if (closed > 0)
        {
            await db.SaveChangesAsync(ct);
            _log.LogInformation("StaleTripCloser auto-closed {Count} trip(s).", closed);
        }
    }
}

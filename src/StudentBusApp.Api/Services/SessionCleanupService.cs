using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;

namespace StudentBusApp.Api.Services;

// Periodically deletes sessions that are long expired or long revoked, so
// the Sessions table doesn't grow forever. Keeps a short grace window
// (7 days) in case recently-revoked sessions are useful for debugging.
public class SessionCleanupService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeSpan RetentionAfterExpiryOrRevocation = TimeSpan.FromDays(7);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SessionCleanupService> _logger;

    public SessionCleanupService(IServiceScopeFactory scopeFactory, ILogger<SessionCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var cutoff = DateTime.UtcNow - RetentionAfterExpiryOrRevocation;

                var deleted = await db.Sessions
                    .Where(s => s.ExpiresAt < cutoff || (s.RevokedAt != null && s.RevokedAt < cutoff))
                    .ExecuteDeleteAsync(stoppingToken);

                if (deleted > 0)
                    _logger.LogInformation("Session cleanup removed {Count} expired/revoked sessions.", deleted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Session cleanup run failed.");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }
}

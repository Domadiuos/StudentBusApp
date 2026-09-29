using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Student> Students => Set<Student>();
    public DbSet<Supervisor> Supervisors => Set<Supervisor>();
    public DbSet<Driver> Drivers => Set<Driver>();
    public DbSet<Bus> Buses => Set<Bus>();
    public DbSet<Models.Route> Routes => Set<Models.Route>();
    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<BoardingEvent> BoardingEvents => Set<BoardingEvent>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<ScanAttempt> ScanAttempts => Set<ScanAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Student>(e =>
        {
            e.HasIndex(s => s.StudentCode).IsUnique();
            e.HasIndex(s => s.QrToken).IsUnique();
        });

        modelBuilder.Entity<Supervisor>(e =>
        {
            e.HasIndex(s => s.Username).IsUnique();
        });

        modelBuilder.Entity<BoardingEvent>(e =>
        {
            // A student cannot have two boarding events of the same TripType
            // on the same date (prevents duplicate Morning scans).
            e.HasIndex(b => new { b.StudentId, b.Date, b.TripType }).IsUnique();

            e.HasOne(b => b.Student)
                .WithMany(s => s.BoardingEvents)
                .HasForeignKey(b => b.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(b => b.Supervisor)
                .WithMany(s => s.BoardingEvents)
                .HasForeignKey(b => b.SupervisorId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(b => b.Trip)
                .WithMany()
                .HasForeignKey(b => b.TripId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Trip>(e =>
        {
            e.HasOne(t => t.Route)
                .WithMany(r => r.Trips)
                .HasForeignKey(t => t.RouteId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(t => t.Bus)
                .WithMany()
                .HasForeignKey(t => t.BusId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne(t => t.Driver)
                .WithMany()
                .HasForeignKey(t => t.DriverId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne(t => t.Supervisor)
                .WithMany()
                .HasForeignKey(t => t.SupervisorId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.HasOne(a => a.Supervisor)
                .WithMany()
                .HasForeignKey(a => a.SupervisorId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ScanAttempt>(e =>
        {
            e.Property(a => a.QrTokenHash).HasMaxLength(16);
            e.HasIndex(a => new { a.Date, a.CreatedAt });

            e.HasOne(a => a.Student)
                .WithMany()
                .HasForeignKey(a => a.StudentId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne(a => a.Supervisor)
                .WithMany()
                .HasForeignKey(a => a.SupervisorId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Indexes for the dashboard queries (filter by day / by trip).
        modelBuilder.Entity<BoardingEvent>().HasIndex(b => b.TripId);
        modelBuilder.Entity<BoardingEvent>().HasIndex(b => new { b.Date, b.Result });
        modelBuilder.Entity<Trip>().HasIndex(t => t.Date);

        modelBuilder.Entity<Session>(e =>
        {
            e.HasIndex(s => s.Token).IsUnique();

            e.HasOne(s => s.Supervisor)
                .WithMany()
                .HasForeignKey(s => s.SupervisorId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

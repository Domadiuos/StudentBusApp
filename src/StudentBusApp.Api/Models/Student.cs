namespace StudentBusApp.Api.Models;

public class Student
{
    public int Id { get; set; }

    // System-generated identity, independent of the school's own student ID.
    // e.g. STU-7F92A1
    public string StudentCode { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;
    public string Grade { get; set; } = string.Empty;
    public string Class { get; set; } = string.Empty;
    public string? Section { get; set; }

    // Random secure token embedded in the QR. Never the student's data itself.
    public string QrToken { get; set; } = string.Empty;

    public bool Active { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<BoardingEvent> BoardingEvents { get; set; } = new List<BoardingEvent>();
}

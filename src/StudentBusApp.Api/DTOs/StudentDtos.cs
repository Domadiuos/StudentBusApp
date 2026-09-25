namespace StudentBusApp.Api.DTOs;

public record CreateStudentRequest(string FullName, string Grade, string Class, string? Section);

public record StudentResponse(
    int Id,
    string StudentCode,
    string FullName,
    string Grade,
    string Class,
    string? Section,
    bool Active
);

// Returned only right after creation / on explicit QR re-issue — the raw
// token is sensitive, so it's never included in the normal StudentResponse.
public record StudentQrResponse(int StudentId, string StudentCode, string QrToken);

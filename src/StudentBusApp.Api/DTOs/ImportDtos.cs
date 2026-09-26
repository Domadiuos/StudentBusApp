namespace StudentBusApp.Api.DTOs;

public record ImportedStudent(int RowNumber, int StudentId, string FullName, string StudentCode, string QrToken);

public record ImportSummary(
    int RowsRead,
    int Created,
    int SkippedDuplicates,
    List<string> Warnings,
    List<ImportedStudent> CreatedStudents
);

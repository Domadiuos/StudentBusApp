using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;
using StudentBusApp.Api.Services;
using System.Net;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/students")]
[Authorize]
public class StudentsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IQrTokenService _qr;
    private readonly IQrImageService _qrImage;
    private readonly IStudentExcelParser _excelParser;
    private readonly ILogger<StudentsController> _logger;

    public StudentsController(AppDbContext db, IQrTokenService qr, IQrImageService qrImage, IStudentExcelParser excelParser, ILogger<StudentsController> logger)
    {
        _db = db;
        _qr = qr;
        _qrImage = qrImage;
        _excelParser = excelParser;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<StudentResponse>>> GetAll([FromQuery] bool activeOnly = true)
    {
        var query = _db.Students.AsQueryable();
        if (activeOnly) query = query.Where(s => s.Active);

        var students = await query
            .OrderBy(s => s.FullName)
            .Select(s => new StudentResponse(s.Id, s.StudentCode, s.FullName, s.Grade, s.Class, s.Section, s.Active))
            .ToListAsync();

        return Ok(students);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<StudentResponse>> GetById(int id)
    {
        var s = await _db.Students.FindAsync(id);
        if (s is null) return NotFound();

        return Ok(new StudentResponse(s.Id, s.StudentCode, s.FullName, s.Grade, s.Class, s.Section, s.Active));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<StudentQrResponse>> Create([FromBody] CreateStudentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            return BadRequest("FullName is required.");

        var student = new Student
        {
            FullName = request.FullName.Trim(),
            Grade = request.Grade,
            Class = request.Class,
            Section = request.Section,
            StudentCode = _qr.GenerateStudentCode(),
            QrToken = _qr.GenerateToken(),
            Active = true
        };

        // Extremely unlikely, but guard against a StudentCode collision.
        for (var attempt = 0; attempt < 5 && await _db.Students.AnyAsync(s => s.StudentCode == student.StudentCode); attempt++)
        {
            student.StudentCode = _qr.GenerateStudentCode();
        }

        _db.Students.Add(student);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = student.Id },
            new StudentQrResponse(student.Id, student.StudentCode, student.QrToken));
    }

    // Re-issue a QR token for a student (e.g. lost/compromised token).
    // The old token stops working immediately since QrToken is overwritten.
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/reissue-qr")]
    public async Task<ActionResult<StudentQrResponse>> ReissueQr(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();

        student.QrToken = _qr.GenerateToken();
        await _db.SaveChangesAsync();

        return Ok(new StudentQrResponse(student.Id, student.StudentCode, student.QrToken));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();

        student.Active = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // Raw QR code as a PNG image, generated from the student's current
    // QrToken. Re-issuing the token (reissue-qr) invalidates any
    // previously printed/downloaded image for this student.
    [Authorize(Roles = "Admin")]
    [HttpGet("{id:int}/qr-image")]
    public async Task<IActionResult> GetQrImage(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();

        var png = _qrImage.GeneratePng(student.QrToken);
        return File(png, "image/png");
    }

    // Printable "Student Bus ID" page: name, student code, and the QR
    // image embedded inline (no separate image request needed to print).
    [Authorize(Roles = "Admin")]
    [HttpGet("{id:int}/id-card")]
    public async Task<IActionResult> GetIdCard(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();

        var png = _qrImage.GeneratePng(student.QrToken);
        var base64 = Convert.ToBase64String(png);
        var safeName = WebUtility.HtmlEncode(student.FullName);
        var safeGrade = WebUtility.HtmlEncode(student.Grade);
        var safeClass = WebUtility.HtmlEncode(student.Class);

        var html = $$"""
        <!DOCTYPE html>
        <html><head><meta charset="UTF-8" />
        <title>Student Bus ID — {{safeName}}</title>
        <style>
          body { font-family: -apple-system, Segoe UI, Roboto, sans-serif; display:flex; justify-content:center; padding:24px; background:#f1f5f9; }
          .card { width: 320px; border: 2px solid #1e293b; border-radius: 16px; padding: 20px; text-align:center; background:white; }
          .card h2 { margin: 0 0 4px; font-size: 1.1rem; color:#334155; }
          .card .name { font-size: 1.4rem; font-weight: 700; margin: 8px 0; }
          .card .meta { color:#64748b; font-size:0.9rem; margin-bottom: 12px; }
          .card img { width: 220px; height: 220px; }
          .card .code { font-family: monospace; font-size: 1rem; margin-top: 10px; letter-spacing: 1px; }
          @media print { body { background: white; } .card { border: 1px solid #000; } }
        </style></head>
        <body>
          <div class="card">
            <h2>Student Bus ID</h2>
            <div class="name">{{safeName}}</div>
            <div class="meta">Grade {{safeGrade}} — Class {{safeClass}}</div>
            <img src="data:image/png;base64,{{base64}}" alt="QR code" />
            <div class="code">{{student.StudentCode}}</div>
          </div>
        </body></html>
        """;

        return Content(html, "text/html");
    }

    // Bulk-create students from a school Excel sheet (e.g. قوائم_الصف_الاول.xlsx).
    // "grade" is supplied by the caller since it isn't reliably present inside
    // the sheet itself (one file per grade in practice). Skips a row whose
    // FullName+Class already exists (active) so the same file can be
    // re-uploaded safely without creating duplicates.
    [Authorize(Roles = "Admin")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<ImportSummary>> Import([FromForm] string grade, IFormFile file)
    {
        if (string.IsNullOrWhiteSpace(grade))
            return BadRequest("grade is required (e.g. \"الصف الأول\").");
        if (file is null || file.Length == 0)
            return BadRequest("file is required.");
        if (file.Length > 10 * 1024 * 1024)
            return BadRequest("The Excel file must be 10 MB or smaller.");
        if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Only .xlsx files are supported.");

        List<ParsedStudentRow> rows;
        var warnings = new List<string>();
        await using (var stream = file.OpenReadStream())
        {
            try
            {
                rows = _excelParser.Parse(stream, out warnings);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Student Excel import failed for uploaded file {FileName}.", Path.GetFileName(file.FileName));
                return BadRequest("Could not read the uploaded Excel file. Check that it is a valid .xlsx workbook.");
            }
        }

        var created = new List<ImportedStudent>();
        var skipped = 0;

        foreach (var row in rows)
        {
            var alreadyExists = await _db.Students.AnyAsync(s =>
                s.FullName == row.FullName && s.Class == row.Class && s.Active);
            if (alreadyExists)
            {
                skipped++;
                continue;
            }

            var student = new Student
            {
                FullName = row.FullName,
                Grade = grade,
                Class = row.Class,
                Section = row.Section,
                StudentCode = _qr.GenerateStudentCode(),
                QrToken = _qr.GenerateToken(),
                Active = true
            };

            for (var attempt = 0; attempt < 5 && await _db.Students.AnyAsync(s => s.StudentCode == student.StudentCode); attempt++)
                student.StudentCode = _qr.GenerateStudentCode();

            _db.Students.Add(student);
            await _db.SaveChangesAsync(); // per-row, so one bad row can't roll back the whole batch

            created.Add(new ImportedStudent(row.RowNumber, student.Id, student.FullName, student.StudentCode, student.QrToken));
        }

        return Ok(new ImportSummary(rows.Count, created.Count, skipped, warnings, created));
    }
}

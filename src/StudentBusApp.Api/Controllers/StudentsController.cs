using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;
using StudentBusApp.Api.Services;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/students")]
public class StudentsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IQrTokenService _qr;

    public StudentsController(AppDbContext db, IQrTokenService qr)
    {
        _db = db;
        _qr = qr;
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
    [HttpPost("{id:int}/reissue-qr")]
    public async Task<ActionResult<StudentQrResponse>> ReissueQr(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();

        student.QrToken = _qr.GenerateToken();
        await _db.SaveChangesAsync();

        return Ok(new StudentQrResponse(student.Id, student.StudentCode, student.QrToken));
    }

    [HttpPut("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();

        student.Active = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

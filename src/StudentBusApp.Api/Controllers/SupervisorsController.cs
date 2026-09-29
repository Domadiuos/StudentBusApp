using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;
using StudentBusApp.Api.Services;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/supervisors")]
[Authorize]
public class SupervisorsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _hasher;

    public SupervisorsController(AppDbContext db, IPasswordHasher hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<SupervisorResponse>>> List()
    {
        var supervisors = await _db.Supervisors
            .Select(s => new SupervisorResponse(s.Id, s.Name, s.Phone, s.Username, s.Active, s.Role.ToString()))
            .ToListAsync();

        return Ok(supervisors);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<SupervisorResponse>> Create([FromBody] CreateSupervisorRequest request)
    {
        if (await _db.Supervisors.AnyAsync(s => s.Username == request.Username))
            return Conflict("Username already exists.");

        var supervisor = new Supervisor
        {
            Name = request.Name,
            Phone = request.Phone,
            Username = request.Username,
            PasswordHash = _hasher.Hash(request.Password),
            Active = true
        };

        _db.Supervisors.Add(supervisor);
        await _db.SaveChangesAsync();

        return Ok(new SupervisorResponse(supervisor.Id, supervisor.Name, supervisor.Phone, supervisor.Username, supervisor.Active, supervisor.Role.ToString()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id}")]
    public async Task<ActionResult<SupervisorResponse>> Update(int id, [FromBody] UpdateSupervisorRequest request)
    {
        var supervisor = await _db.Supervisors.FindAsync(id);
        if (supervisor is null) return NotFound();

        supervisor.Name = request.Name;
        supervisor.Phone = request.Phone;
        await _db.SaveChangesAsync();

        return Ok(new SupervisorResponse(supervisor.Id, supervisor.Name, supervisor.Phone, supervisor.Username, supervisor.Active, supervisor.Role.ToString()));
    }

    [Authorize(Roles = "Admin")]
    [HttpPatch("{id}/deactivate")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var supervisor = await _db.Supervisors.FindAsync(id);
        if (supervisor is null) return NotFound();

        supervisor.Active = false;
        await _db.SaveChangesAsync();

        // Revoke every active session for this supervisor immediately —
        // deactivation should take effect on their next request, not
        // whenever their token happens to expire.
        var now = DateTime.UtcNow;
        await _db.Sessions
            .Where(s => s.SupervisorId == id && s.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAt, now));

        return NoContent();
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupervisorResponse>> GetById(int id)
    {
        var s = await _db.Supervisors.FindAsync(id);
        if (s is null) return NotFound();
        return Ok(new SupervisorResponse(s.Id, s.Name, s.Phone, s.Username, s.Active, s.Role.ToString()));
    }

    [HttpPatch("{id}/password")]
    public async Task<IActionResult> ChangePassword(int id, [FromBody] ChangePasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            return BadRequest("New password must be at least 8 characters.");

        var currentUserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var isSelf = currentUserId == id;
        var isAdmin = User.IsInRole("Admin");

        if (!isSelf && !isAdmin)
            return Forbid();

        var supervisor = await _db.Supervisors.FindAsync(id);
        if (supervisor is null) return NotFound();

        if (isSelf)
        {
            if (string.IsNullOrWhiteSpace(request.OldPassword) || !_hasher.Verify(request.OldPassword, supervisor.PasswordHash))
                return Unauthorized("Old password is incorrect.");
        }
        // Admin changing someone else's password doesn't need the old one.

        supervisor.PasswordHash = _hasher.Hash(request.NewPassword);
        await _db.SaveChangesAsync();

        // Force re-login everywhere: any token issued under the old
        // password stops working the moment the password changes.
        var now = DateTime.UtcNow;
        await _db.Sessions
            .Where(s => s.SupervisorId == id && s.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RevokedAt, now));

        return NoContent();
    }

    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        var supervisor = await _db.Supervisors.FirstOrDefaultAsync(s => s.Username == request.Username && s.Active);
        if (supervisor is null || !_hasher.Verify(request.Password, supervisor.PasswordHash))
            return Unauthorized("Invalid username or password.");

        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToBase64String(tokenBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var session = new Session
        {
            SupervisorId = supervisor.Id,
            Token = token,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(12)
        };

        _db.Sessions.Add(session);
        await _db.SaveChangesAsync();

        return Ok(new LoginResponse(token,
            new SupervisorResponse(supervisor.Id, supervisor.Name, supervisor.Phone, supervisor.Username, supervisor.Active, supervisor.Role.ToString())));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var token = User.FindFirstValue(SessionTokenAuthHandler.TokenClaimType);
        if (token is null) return Unauthorized();

        var session = await _db.Sessions.FirstOrDefaultAsync(s => s.Token == token);
        if (session is not null && session.RevokedAt is null)
        {
            session.RevokedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return NoContent();
    }
}

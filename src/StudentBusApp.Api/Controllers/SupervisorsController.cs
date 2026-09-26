using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;
using StudentBusApp.Api.Services;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/supervisors")]
public class SupervisorsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _hasher;

    public SupervisorsController(AppDbContext db, IPasswordHasher hasher)
    {
        _db = db;
        _hasher = hasher;
    }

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

        return Ok(new SupervisorResponse(supervisor.Id, supervisor.Name, supervisor.Phone, supervisor.Username, supervisor.Active));
    }

    // NOTE: returns the supervisor's own id, no session/token. The scanning
    // client is expected to hold onto supervisorId locally and send it with
    // every boarding scan. Fine for local testing / a single trusted device
    // per supervisor; replace with real token auth before any real rollout.
    [HttpPost("login")]
    public async Task<ActionResult<SupervisorResponse>> Login([FromBody] LoginRequest request)
    {
        var supervisor = await _db.Supervisors.FirstOrDefaultAsync(s => s.Username == request.Username && s.Active);
        if (supervisor is null || !_hasher.Verify(request.Password, supervisor.PasswordHash))
            return Unauthorized("Invalid username or password.");

        return Ok(new SupervisorResponse(supervisor.Id, supervisor.Name, supervisor.Phone, supervisor.Username, supervisor.Active));
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/drivers")]
[Authorize]
public class DriversController : ControllerBase
{
    private readonly AppDbContext _db;
    public DriversController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<DriverResponse>>> GetAll([FromQuery] bool activeOnly = true)
    {
        var query = _db.Drivers.AsQueryable();
        if (activeOnly) query = query.Where(d => d.Active);

        var drivers = await query
            .Select(d => new DriverResponse(d.Id, d.Name, d.Phone, d.Active))
            .ToListAsync();
        return Ok(drivers);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<DriverResponse>> Create([FromBody] CreateDriverRequest request)
    {
        var driver = new Driver { Name = request.Name, Phone = request.Phone, Active = true };
        _db.Drivers.Add(driver);
        await _db.SaveChangesAsync();
        return Ok(new DriverResponse(driver.Id, driver.Name, driver.Phone, driver.Active));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var driver = await _db.Drivers.FindAsync(id);
        if (driver is null) return NotFound();

        driver.Active = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

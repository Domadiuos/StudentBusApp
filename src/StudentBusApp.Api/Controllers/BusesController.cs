using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;
using StudentBusApp.Api.Models;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/buses")]
[Authorize]
public class BusesController : ControllerBase
{
    private readonly AppDbContext _db;
    public BusesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<BusResponse>>> GetAll()
    {
        var buses = await _db.Buses
            .Select(b => new BusResponse(b.Id, b.VehicleNumber, b.SeatCapacity, b.Status))
            .ToListAsync();
        return Ok(buses);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<BusResponse>> Create([FromBody] CreateBusRequest request)
    {
        if (request.SeatCapacity <= 0)
            return BadRequest("SeatCapacity must be greater than zero.");

        var bus = new Bus
        {
            VehicleNumber = request.VehicleNumber,
            SeatCapacity = request.SeatCapacity,
            Status = BusStatus.Active
        };

        _db.Buses.Add(bus);
        await _db.SaveChangesAsync();

        return Ok(new BusResponse(bus.Id, bus.VehicleNumber, bus.SeatCapacity, bus.Status));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:int}/status")]
    public async Task<ActionResult<BusResponse>> UpdateStatus(int id, [FromBody] UpdateBusStatusRequest request)
    {
        var bus = await _db.Buses.FindAsync(id);
        if (bus is null) return NotFound();

        bus.Status = request.Status;
        await _db.SaveChangesAsync();

        return Ok(new BusResponse(bus.Id, bus.VehicleNumber, bus.SeatCapacity, bus.Status));
    }
}

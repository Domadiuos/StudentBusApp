using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentBusApp.Api.Data;
using StudentBusApp.Api.DTOs;

namespace StudentBusApp.Api.Controllers;

[ApiController]
[Route("api/routes")]
[Authorize]
public class RoutesController : ControllerBase
{
    private readonly AppDbContext _db;
    public RoutesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<RouteResponse>>> GetAll()
    {
        var routes = await _db.Routes
            .Select(r => new RouteResponse(r.Id, r.Name, r.Description, r.Active))
            .ToListAsync();
        return Ok(routes);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<RouteResponse>> Create([FromBody] CreateRouteRequest request)
    {
        var route = new Models.Route { Name = request.Name, Description = request.Description, Active = true };
        _db.Routes.Add(route);
        await _db.SaveChangesAsync();
        return Ok(new RouteResponse(route.Id, route.Name, route.Description, route.Active));
    }
}

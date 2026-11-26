using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PNMaterialsContracts;
using PNMaterialsInfrastructure;

namespace PNMaterialsAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UnitsController : ControllerBase
{
    private readonly AppDbContext _db;

    public UnitsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<UnitDto>>> GetUnits(CancellationToken cancellationToken)
    {
        var units = await _db.Units
            .OrderBy(u => u.Id)
            .Select(u => new UnitDto { Id = u.Id, Name = u.Name })
            .ToListAsync(cancellationToken);

        return Ok(units);
    }
}
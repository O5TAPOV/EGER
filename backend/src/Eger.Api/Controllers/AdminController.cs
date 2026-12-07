using Eger.Application.Dtos;
using Eger.Application.Services;
using Eger.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Eger.Api.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly SeedService _seed;
    private readonly AuditService _audit;

    public AdminController(SeedService seed, AuditService audit)
    {
        _seed = seed;
        _audit = audit;
    }

    [HttpPost("seed")]
    public async Task<ActionResult<SeedResult>> Seed(CancellationToken ct)
    {
        return Ok(await _seed.GenerateAsync(ct));
    }

    [HttpGet("audit")]
    public async Task<ActionResult<IReadOnlyList<GradeAuditResponse>>> Audit(
        [FromQuery] string? subjectId,
        [FromQuery] string? studentId,
        [FromQuery] int? limit,
        CancellationToken ct)
    {
        return Ok(await _audit.ListAsync(subjectId, studentId, limit, ct));
    }
}

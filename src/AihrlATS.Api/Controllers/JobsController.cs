using AihrlATS.Api.Data;
using AihrlATS.Api.DTOs;
using AihrlATS.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AihrlATS.Api.Controllers;

[ApiController]
[Route("api/jobs")]
public class JobsController : ControllerBase
{
    private readonly AppDbContext _db;

    public JobsController(AppDbContext db) => _db = db;

    // POST /api/jobs
    [HttpPost]
    public async Task<IActionResult> CreateJob([FromBody] CreateJobRequest req)
    {
        var job = new Job
        {
            Id = Guid.NewGuid(),
            Title = req.Title,
            Description = req.Description,
            Location = req.Location,
            Status = "open",
            CreatedAt = DateTime.UtcNow
        };

        _db.Jobs.Add(job);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetJob), new { id = job.Id }, ToResponse(job));
    }

    // GET /api/jobs?status=open&page=1&pageSize=20
    [HttpGet]
    public async Task<IActionResult> ListJobs(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return Problem("page must be >= 1 and pageSize must be between 1 and 100", statusCode: 400);

        var query = _db.Jobs.AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (status != "open" && status != "closed")
                return Problem("status must be 'open' or 'closed'", statusCode: 400);

            query = query.Where(j => j.Status == status);
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(j => j.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(j => ToResponse(j))
            .ToListAsync();

        return Ok(new PagedResult<JobResponse>(items, page, pageSize, total));
    }

    // GET /api/jobs/{id}
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetJob(Guid id)
    {
        var job = await _db.Jobs.FindAsync(id);
        if (job is null) return NotFound(Problem($"Job {id} not found", statusCode: 404));
        return Ok(ToResponse(job));
    }

    private static JobResponse ToResponse(Job j) =>
        new(j.Id, j.Title, j.Description, j.Location, j.Status, j.CreatedAt);
}

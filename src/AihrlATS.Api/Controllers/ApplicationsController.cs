using AihrlATS.Api.Data;
using AihrlATS.Api.DTOs;
using AihrlATS.Api.Middleware;
using AihrlATS.Api.Models;
using AihrlATS.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AihrlATS.Api.Controllers;

[ApiController]
public class ApplicationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IStageTransitionService _stages;
    private readonly NotificationQueue _notificationQueue;

    public ApplicationsController(
        AppDbContext db,
        IStageTransitionService stages,
        NotificationQueue notificationQueue)
    {
        _db = db;
        _stages = stages;
        _notificationQueue = notificationQueue;
    }

    // ── POST /api/jobs/{jobId}/applications ──────────────────────────────────
    // Public-ish: no X-Team-Member-Id required
    [HttpPost("api/jobs/{jobId:guid}/applications")]
    public async Task<IActionResult> Apply(Guid jobId, [FromBody] CreateApplicationRequest req)
    {
        var job = await _db.Jobs.FindAsync(jobId);
        if (job is null) return NotFound(Problem($"Job {jobId} not found", statusCode: 404));

        // Duplicate check: same email + same job
        var duplicate = await _db.Applications
            .AnyAsync(a => a.JobId == jobId && a.CandidateEmail == req.CandidateEmail);

        if (duplicate)
            return Conflict(Problem(
                "A candidate with this email has already applied to this job",
                statusCode: 409));

        var application = new Application
        {
            Id = Guid.NewGuid(),
            JobId = jobId,
            CandidateName = req.CandidateName,
            CandidateEmail = req.CandidateEmail,
            CoverLetter = req.CoverLetter,
            Stage = "applied",
            CreatedAt = DateTime.UtcNow
        };

        _db.Applications.Add(application);
        await _db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetApplication),
            new { id = application.Id },
            ToSummary(application));
    }

    // ── GET /api/jobs/{jobId}/applications?stage=screening ──────────────────
    [HttpGet("api/jobs/{jobId:guid}/applications")]
    public async Task<IActionResult> ListApplications(Guid jobId, [FromQuery] string? stage)
    {
        var job = await _db.Jobs.FindAsync(jobId);
        if (job is null) return NotFound(Problem($"Job {jobId} not found", statusCode: 404));

        var query = _db.Applications.Where(a => a.JobId == jobId);

        if (!string.IsNullOrWhiteSpace(stage))
            query = query.Where(a => a.Stage == stage);

        var apps = await query
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => ToSummary(a))
            .ToListAsync();

        return Ok(apps);
    }

    // ── GET /api/applications/{id} (full profile) ────────────────────────────
    [HttpGet("api/applications/{id:guid}")]
    public async Task<IActionResult> GetApplication(Guid id)
    {
        var app = await _db.Applications
            .Include(a => a.Notes).ThenInclude(n => n.CreatedBy)
            .Include(a => a.Scores).ThenInclude(s => s.SetBy)
            .Include(a => a.StageHistories).ThenInclude(h => h.ChangedBy)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (app is null) return NotFound(Problem($"Application {id} not found", statusCode: 404));

        return Ok(new ApplicationProfileResponse(
            app.Id,
            app.JobId,
            app.CandidateName,
            app.CandidateEmail,
            app.CoverLetter,
            app.Stage,
            app.CreatedAt,
            app.Scores.Select(s => new ScoreResponse(
                s.Dimension, s.Score, s.Comment, s.SetBy.Name, s.SetAt)),
            app.Notes.OrderByDescending(n => n.CreatedAt).Select(n => new NoteResponse(
                n.Id, n.Type, n.Description, n.CreatedBy.Name, n.CreatedAt)),
            app.StageHistories.OrderBy(h => h.ChangedAt).Select(h => new StageHistoryResponse(
                h.FromStage, h.ToStage, h.ChangedBy.Name, h.ChangedAt, h.Reason))
        ));
    }

    // ── PATCH /api/applications/{id}/stage ───────────────────────────────────
    [HttpPatch("api/applications/{id:guid}/stage")]
    public async Task<IActionResult> MoveStage(Guid id, [FromBody] MoveStageRequest req)
    {
        var (valid, memberId, error) = await TeamMemberHeader.ResolveAsync(Request, _db);
        if (!valid) return error!;

        var app = await _db.Applications.FindAsync(id);
        if (app is null) return NotFound(Problem($"Application {id} not found", statusCode: 404));

        if (!_stages.IsValidTransition(app.Stage, req.Stage))
        {
            return BadRequest(Problem(
                $"Invalid stage transition: '{app.Stage}' → '{req.Stage}'",
                statusCode: 400));
        }

        var history = new StageHistory
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            FromStage = app.Stage,
            ToStage = req.Stage,
            ChangedById = memberId,
            ChangedAt = DateTime.UtcNow,
            Reason = req.Reason
        };

        app.Stage = req.Stage;
        _db.StageHistories.Add(history);
        await _db.SaveChangesAsync();

        // Part 2 Option A: dispatch async notification for terminal stages
        if (_stages.IsTerminal(req.Stage))
            await _notificationQueue.EnqueueAsync(new NotificationMessage(app.Id, req.Stage));

        return Ok(ToSummary(app));
    }

    // ── POST /api/applications/{id}/notes ────────────────────────────────────
    [HttpPost("api/applications/{id:guid}/notes")]
    public async Task<IActionResult> AddNote(Guid id, [FromBody] CreateNoteRequest req)
    {
        var (valid, memberId, error) = await TeamMemberHeader.ResolveAsync(Request, _db);
        if (!valid) return error!;

        var validTypes = new[] { "general", "screening", "interview", "reference_check", "red_flag" };
        if (!validTypes.Contains(req.Type))
            return BadRequest(Problem($"Invalid note type. Must be one of: {string.Join(", ", validTypes)}", statusCode: 400));

        var app = await _db.Applications.FindAsync(id);
        if (app is null) return NotFound(Problem($"Application {id} not found", statusCode: 404));

        var note = new ApplicationNote
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            Type = req.Type,
            Description = req.Description,
            CreatedById = memberId,
            CreatedAt = DateTime.UtcNow
        };

        _db.ApplicationNotes.Add(note);
        await _db.SaveChangesAsync();

        await _db.Entry(note).Reference(n => n.CreatedBy).LoadAsync();

        return CreatedAtAction(nameof(GetNotes), new { id = app.Id },
            new NoteResponse(note.Id, note.Type, note.Description, note.CreatedBy.Name, note.CreatedAt));
    }

    // ── GET /api/applications/{id}/notes ─────────────────────────────────────
    [HttpGet("api/applications/{id:guid}/notes")]
    public async Task<IActionResult> GetNotes(Guid id)
    {
        var app = await _db.Applications.FindAsync(id);
        if (app is null) return NotFound(Problem($"Application {id} not found", statusCode: 404));

        var notes = await _db.ApplicationNotes
            .Where(n => n.ApplicationId == id)
            .Include(n => n.CreatedBy)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NoteResponse(n.Id, n.Type, n.Description, n.CreatedBy.Name, n.CreatedAt))
            .ToListAsync();

        return Ok(notes);
    }

    // ── PUT /api/applications/{id}/scores/{dimension} ────────────────────────
    [HttpPut("api/applications/{id:guid}/scores/{dimension}")]
    public async Task<IActionResult> SetScore(Guid id, string dimension, [FromBody] SetScoreRequest req)
    {
        var (valid, memberId, error) = await TeamMemberHeader.ResolveAsync(Request, _db);
        if (!valid) return error!;

        var validDimensions = new[] { "culture-fit", "interview", "assessment" };
        if (!validDimensions.Contains(dimension))
            return BadRequest(Problem($"Invalid dimension. Must be one of: {string.Join(", ", validDimensions)}", statusCode: 400));

        var app = await _db.Applications.FindAsync(id);
        if (app is null) return NotFound(Problem($"Application {id} not found", statusCode: 404));

        // PUT semantics: upsert (overwrite if already exists)
        var existing = await _db.ApplicationScores
            .FirstOrDefaultAsync(s => s.ApplicationId == id && s.Dimension == dimension);

        if (existing is not null)
        {
            existing.Score = req.Score;
            existing.Comment = req.Comment;
            existing.SetById = memberId;
            existing.SetAt = DateTime.UtcNow;
        }
        else
        {
            _db.ApplicationScores.Add(new ApplicationScore
            {
                Id = Guid.NewGuid(),
                ApplicationId = id,
                Dimension = dimension,
                Score = req.Score,
                Comment = req.Comment,
                SetById = memberId,
                SetAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static ApplicationSummaryResponse ToSummary(Application a) =>
        new(a.Id, a.JobId, a.CandidateName, a.CandidateEmail, a.Stage, a.CreatedAt);
}

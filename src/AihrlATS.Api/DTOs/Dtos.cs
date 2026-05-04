using System.ComponentModel.DataAnnotations;

namespace AihrlATS.Api.DTOs;

// ── Jobs ────────────────────────────────────────────────────────────────────

public record CreateJobRequest(
    [Required][MaxLength(300)] string Title,
    [Required] string Description,
    [Required][MaxLength(200)] string Location
);

public record JobResponse(
    Guid Id,
    string Title,
    string Description,
    string Location,
    string Status,
    DateTime CreatedAt
);

public record PagedResult<T>(
    IEnumerable<T> Items,
    int Page,
    int PageSize,
    int TotalCount
);

// ── Applications ─────────────────────────────────────────────────────────────

public record CreateApplicationRequest(
    [Required][MaxLength(200)] string CandidateName,
    [Required][EmailAddress][MaxLength(200)] string CandidateEmail,
    string? CoverLetter
);

public record ApplicationSummaryResponse(
    Guid Id,
    Guid JobId,
    string CandidateName,
    string CandidateEmail,
    string Stage,
    DateTime CreatedAt
);

public record ApplicationProfileResponse(
    Guid Id,
    Guid JobId,
    string CandidateName,
    string CandidateEmail,
    string? CoverLetter,
    string Stage,
    DateTime CreatedAt,
    IEnumerable<ScoreResponse> Scores,
    IEnumerable<NoteResponse> Notes,
    IEnumerable<StageHistoryResponse> StageHistory
);

// ── Stage Transition ─────────────────────────────────────────────────────────

public record MoveStageRequest(
    [Required] string Stage,
    string? Reason
);

// ── Notes ─────────────────────────────────────────────────────────────────────

public record CreateNoteRequest(
    [Required] string Type,        // general | screening | interview | reference_check | red_flag
    [Required] string Description
);

public record NoteResponse(
    Guid Id,
    string Type,
    string Description,
    string AuthorName,
    DateTime CreatedAt
);

// ── Scores ────────────────────────────────────────────────────────────────────

public record SetScoreRequest(
    [Range(1, 5)] int Score,
    string? Comment
);

public record ScoreResponse(
    string Dimension,
    int Score,
    string? Comment,
    string SetByName,
    DateTime SetAt
);

// ── Stage History ─────────────────────────────────────────────────────────────

public record StageHistoryResponse(
    string FromStage,
    string ToStage,
    string ChangedByName,
    DateTime ChangedAt,
    string? Reason
);

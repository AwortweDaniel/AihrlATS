namespace AihrlATS.Api.Models;

public class Application
{
    public Guid Id { get; set; }

    public Guid JobId { get; set; }
    public Job Job { get; set; } = null!;

    public string CandidateName { get; set; } = string.Empty;
    public string CandidateEmail { get; set; } = string.Empty;
    public string? CoverLetter { get; set; }

    public string Stage { get; set; } = "applied"; // applied | screening | interview | offer | hired | rejected
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ApplicationNote> Notes { get; set; } = new List<ApplicationNote>();
    public ICollection<StageHistory> StageHistories { get; set; } = new List<StageHistory>();
    public ICollection<ApplicationScore> Scores { get; set; } = new List<ApplicationScore>();
}

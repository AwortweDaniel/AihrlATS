namespace AihrlATS.Api.Models;

public class ApplicationScore
{
    public Guid Id { get; set; }

    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    public string Dimension { get; set; } = string.Empty; // culture_fit | interview | assessment

    public int Score { get; set; }       // 1–5
    public string? Comment { get; set; }

    public Guid SetById { get; set; }
    public TeamMember SetBy { get; set; } = null!;
    public DateTime SetAt { get; set; } = DateTime.UtcNow;
}

namespace AihrlATS.Api.Models;

public class ApplicationNote
{
    public Guid Id { get; set; }

    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    public string Type { get; set; } = string.Empty; // general | screening | interview | reference_check | red_flag
    public string Description { get; set; } = string.Empty;

    public Guid CreatedById { get; set; }
    public TeamMember CreatedBy { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

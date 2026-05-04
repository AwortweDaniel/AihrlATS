namespace AihrlATS.Api.Models;

public class TeamMember
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty; // recruiter | hiring_manager

    public ICollection<ApplicationNote> Notes { get; set; } = new List<ApplicationNote>();
    public ICollection<StageHistory> StageChanges { get; set; } = new List<StageHistory>();
    public ICollection<ApplicationScore> Scores { get; set; } = new List<ApplicationScore>();
}

namespace AihrlATS.Api.Models;

public class Notification
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public string Type { get; set; } = string.Empty; // hired_notification | rejected_notification
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}

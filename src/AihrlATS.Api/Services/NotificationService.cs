using System.Threading.Channels;
using AihrlATS.Api.Data;
using AihrlATS.Api.Models;

namespace AihrlATS.Api.Services;

// Message queued when an application reaches hired/rejected
public record NotificationMessage(Guid ApplicationId, string Stage);

// Channel-based queue — push here from the controller
public class NotificationQueue
{
    private readonly Channel<NotificationMessage> _channel =
        Channel.CreateUnbounded<NotificationMessage>();

    public ValueTask EnqueueAsync(NotificationMessage msg) =>
        _channel.Writer.WriteAsync(msg);

    public IAsyncEnumerable<NotificationMessage> ReadAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}

// BackgroundService processes the queue, writes a log line + DB row
public class NotificationWorker : BackgroundService
{
    private readonly NotificationQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationWorker> _logger;

    public NotificationWorker(
        NotificationQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var msg in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                // Simulate sending a notification email
                _logger.LogInformation(
                    "[NOTIFICATION] Application {ApplicationId} moved to '{Stage}' — email sent.",
                    msg.ApplicationId, msg.Stage);

                // Persist to notifications table
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    ApplicationId = msg.ApplicationId,
                    Type = $"{msg.Stage}_notification",
                    SentAt = DateTime.UtcNow
                });

                await db.SaveChangesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to process notification for Application {ApplicationId}", msg.ApplicationId);
            }
        }
    }
}

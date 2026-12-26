using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>Hands pending stored messages to the email and text providers, once a minute (retries are scheduled by the dispatcher itself).</summary>
[ScopedLifetime]
public class NotificationDispatchJob : RecurringJobBase
{
    private readonly INotificationDispatcher _dispatcher;

    public NotificationDispatchJob(IServiceConfiguration serviceConfiguration, INotificationDispatcher dispatcher)
        : base(serviceConfiguration)
    {
        _dispatcher = dispatcher.ThrowIfArgumentNull();
    }

    // Every minute.
    public override string CronExpression => "0 * * * * *";

    public override async Task Process()
    {
        var sent = await _dispatcher.DispatchPending();
        if (sent > 0)
            _logger.LogInformation("Dispatched {Count} messages.", sent);
    }
}

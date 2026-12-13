using MediCare.API.Options;
using MediCare.Services.NotificationDelivery;
using Microsoft.Extensions.Options;

namespace MediCare.API.Workers;

public sealed class NotificationDispatchWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly NotificationWorkerOptions _options;
    private readonly ILogger<NotificationDispatchWorker> _logger;

    public NotificationDispatchWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<NotificationWorkerOptions> options,
        ILogger<NotificationDispatchWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Notification dispatch worker is disabled.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Clamp(_options.PollSeconds, 5, 600));

        _logger.LogInformation(
            "Notification dispatch worker started (every {Seconds}s).",
            interval.TotalSeconds);

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

            using var timer = new PeriodicTimer(interval);

            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();

            var service = scope.ServiceProvider
                .GetRequiredService<INotificationEmailService>();

            var scheduled = await service.ScheduleRemindersAsync(cancellationToken);
            var processed = await service.ProcessDueAsync(cancellationToken);

            if (scheduled > 0 || processed > 0)
            {
                _logger.LogInformation(
                    "Notification cycle: {Scheduled} reminder(s) scheduled, {Processed} email(s) processed.",
                    scheduled,
                    processed);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Notification dispatch cycle failed.");
        }
    }
}
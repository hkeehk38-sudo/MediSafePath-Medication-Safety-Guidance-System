using MediCare.Data.Constants;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.Common;
using MediCare.Services.DTOs;
using MediCare.Services.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MediCare.Services.NotificationDelivery;

public sealed record FailedEmailDto(
    Guid Id,
    string Type,
    int Attempts,
    string? LastError,
    DateTime CreatedAtUtc);

public sealed record EmailQueueStatusDto(
    int Pending,
    int Processing,
    int Sent,
    int Failed,
    int Cancelled,
    IReadOnlyList<FailedEmailDto> RecentFailures);

public interface INotificationEmailService
{
    Task<int> ScheduleRemindersAsync(CancellationToken cancellationToken = default);

    Task<int> ProcessDueAsync(CancellationToken cancellationToken = default);

    Task<ServiceResult<EmailQueueStatusDto>> GetStatusAsync(
        CancellationToken cancellationToken = default);

    Task<ServiceResult<bool>> RetryFailedAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default);
}

public sealed class NotificationEmailService : INotificationEmailService
{
    private const int MaxAttempts = 5;
    private const int BatchSize = 20;
    private const int LockMinutes = 5;
    private const int ReminderGraceMinutes = 60;
    private const int DefaultReminderLeadHours = 24;

    private static readonly int[] BackoffMinutes = { 1, 5, 15, 60 };

    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationOutboxRepository _outbox;
    private readonly INotificationEmailSender _sender;
    private readonly ILogger<NotificationEmailService> _logger;

    public NotificationEmailService(
        IUnitOfWork unitOfWork,
        INotificationOutboxRepository outbox,
        INotificationEmailSender sender,
        ILogger<NotificationEmailService> logger)
    {
        _unitOfWork = unitOfWork;
        _outbox = outbox;
        _sender = sender;
        _logger = logger;
    }

    public async Task<int> ScheduleRemindersAsync(
        CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.ClinicSettings.GetAllAsync(cancellationToken);
        var leadHours = ReadLeadHours(settings);

        var now = DateTime.UtcNow;

        var toStart = now.AddHours(leadHours);
        var fromStart = toStart.AddMinutes(-ReminderGraceMinutes);

        var candidates = await _outbox.GetReminderCandidatesAsync(
            fromStart, toStart, now, 500, cancellationToken);

        if (candidates.Count == 0)
        {
            return 0;
        }

        var keys = candidates
            .Select(c => ReminderKey(c.AppointmentId, c.StartUtc))
            .ToList();

        var existing = await _outbox.GetExistingDedupKeysAsync(keys, cancellationToken);

        var created = 0;

        foreach (var candidate in candidates)
        {
            var key = ReminderKey(candidate.AppointmentId, candidate.StartUtc);

            if (existing.Contains(key))
            {
                continue;
            }

            try
            {
                await _outbox.AddAsync(
                    new Notification
                    {
                        Id = Guid.NewGuid(),
                        UserId = candidate.PatientUserId,
                        AppointmentId = candidate.AppointmentId,
                        Channel = NotificationChannel.Email,
                        Status = NotificationStatus.Pending,
                        Type = NotificationTypes.AppointmentReminder24h,
                        Payload = "{}",
                        DedupKey = key,
                        ScheduledAtUtc = now,
                        CreatedAtUtc = now
                    },
                    cancellationToken);

                await _unitOfWork.SaveChangesAsync(cancellationToken);
                created++;
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception))
            {
                _outbox.ClearTracking();
            }
        }

        return created;
    }

    public async Task<int> ProcessDueAsync(
        CancellationToken cancellationToken = default)
    {
        var ids = await _outbox.GetDueIdsAsync(
            DateTime.UtcNow, BatchSize, cancellationToken);

        if (ids.Count == 0)
        {
            return 0;
        }

        var settings = await _unitOfWork.ClinicSettings.GetAllAsync(cancellationToken);
        var timeZone = ClinicTime.Resolve(settings);

        var processed = 0;

        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var claimed = await _outbox.TryClaimAsync(
                id,
                DateTime.UtcNow,
                DateTime.UtcNow.AddMinutes(LockMinutes),
                cancellationToken);

            if (!claimed)
            {
                continue;
            }

            await SendOneAsync(id, timeZone, cancellationToken);
            processed++;
        }

        return processed;
    }

    private async Task SendOneAsync(
        Guid id,
        TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        var data = await _outbox.GetForSendingAsync(id, cancellationToken);

        if (data is null)
        {
            return;
        }

        var now = DateTime.UtcNow;

        if (!data.UserIsActive || string.IsNullOrWhiteSpace(data.Email))
        {
            await _outbox.MarkCancelledAsync(
                id, "Recipient is inactive or has no email address.", cancellationToken);
            return;
        }

        if (!data.EmailEnabled)
        {
            await _outbox.MarkCancelledAsync(
                id, "Disabled by user preference.", cancellationToken);
            return;
        }

        if (data.Type == NotificationTypes.AppointmentReminder24h)
        {
            var stillValid =
                data.AppointmentId.HasValue &&
                data.AppointmentStartUtc.HasValue &&
                data.AppointmentCurrentStatus == AppointmentStatus.Confirmed &&
                data.AppointmentStartUtc.Value > now &&
                ReminderKey(data.AppointmentId.Value, data.AppointmentStartUtc.Value)
                    == data.DedupKey;

            if (!stillValid)
            {
                await _outbox.MarkCancelledAsync(
                    id,
                    "Appointment is no longer confirmed or its time changed.",
                    cancellationToken);
                return;
            }
        }

        DateTime? startLocal = data.AppointmentStartUtc.HasValue
            ? ClinicTime.ToLocal(data.AppointmentStartUtc.Value, timeZone)
            : null;

        var content = NotificationEmailTemplates.Build(
            data.Type,
            new EmailTemplateContext(
                data.FullName,
                data.DoctorName,
                data.PatientName,
                startLocal,
                data.DoctorUserId.HasValue && data.DoctorUserId.Value == data.UserId));

        if (content is null)
        {
            await _outbox.MarkCancelledAsync(
                id, "No email template for this notification type.", cancellationToken);
            return;
        }

        try
        {
            await _sender.SendAsync(
                data.Email!, data.FullName, content, cancellationToken);

            await _outbox.MarkSentAsync(id, DateTime.UtcNow, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var attempts = data.Attempts + 1;
            var error = DescribeError(exception, data.Email!);

            var permanent = exception is FormatException;

            if (permanent || attempts >= MaxAttempts)
            {
                await _outbox.MarkFailedAsync(id, attempts, error, cancellationToken);
            }
            else
            {
                var delay = BackoffMinutes[Math.Min(attempts - 1, BackoffMinutes.Length - 1)];

                await _outbox.MarkRetryAsync(
                    id,
                    attempts,
                    DateTime.UtcNow.AddMinutes(delay),
                    error,
                    cancellationToken);
            }

            _logger.LogWarning(
                "Email notification {NotificationId} failed on attempt {Attempt} ({ExceptionType})",
                id,
                attempts,
                exception.GetType().Name);
        }
    }

    public async Task<ServiceResult<EmailQueueStatusDto>> GetStatusAsync(
        CancellationToken cancellationToken = default)
    {
        var counts = await _outbox.GetStatusCountsAsync(cancellationToken);
        var failures = await _outbox.GetRecentFailedAsync(20, cancellationToken);

        int Count(NotificationStatus status) =>
            counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0;

        return ServiceResult<EmailQueueStatusDto>.Success(
            new EmailQueueStatusDto(
                Count(NotificationStatus.Pending),
                Count(NotificationStatus.Processing),
                Count(NotificationStatus.Sent),
                Count(NotificationStatus.Failed),
                Count(NotificationStatus.Cancelled),
                failures
                    .Select(f => new FailedEmailDto(
                        f.Id, f.Type, f.Attempts, f.LastError, f.CreatedAtUtc))
                    .ToList()));
    }

    public async Task<ServiceResult<bool>> RetryFailedAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var requeued = await _outbox.RequeueFailedAsync(
            notificationId, DateTime.UtcNow, cancellationToken);

        return requeued
            ? ServiceResult<bool>.Success(true)
            : ServiceResult<bool>.Failure(
                ServiceError.NotFound,
                "No failed email notification was found with this id.");
    }

    private static string ReminderKey(Guid appointmentId, DateTime startUtc) =>
        $"R:{appointmentId:N}:{startUtc.Ticks}:Email";

    private static int ReadLeadHours(IReadOnlyDictionary<string, string> settings)
    {
        var hours = settings.TryGetValue(ClinicSettingKeys.ReminderLeadHours, out var raw) &&
                    int.TryParse(raw, out var parsed)
            ? parsed
            : DefaultReminderLeadHours;

        return Math.Clamp(hours, 1, 72);
    }

    private static string DescribeError(Exception exception, string email)
    {
        var message = exception.Message.Replace(
            email,
            "[email]",
            StringComparison.OrdinalIgnoreCase);

        var text = $"{exception.GetType().Name}: {message}";

        return text.Length > 900 ? text[..900] : text;
    }

    private static bool IsUniqueViolation(Exception exception)
    {
        for (Exception? current = exception;
             current is not null;
             current = current.InnerException)
        {
            if (current is SqlException sql &&
                (sql.Number == 2601 || sql.Number == 2627))
            {
                return true;
            }
        }

        return false;
    }
}
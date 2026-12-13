using System.Globalization;
using MediCare.Data.Constants;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.Common;
using MediCare.Services.DTOs;

namespace MediCare.Services.AdminManagement;

public interface IAdminSettingsService
{
    Task<ServiceResult<ClinicSettingsDto>> GetAsync(
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ClinicSettingsDto>> UpdateAsync(
        Guid adminUserId,
        UpdateClinicSettingsRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}

public sealed class AdminSettingsService : IAdminSettingsService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAdminManagementRepository _repository;

    public AdminSettingsService(
        IUnitOfWork unitOfWork,
        IAdminManagementRepository repository)
    {
        _unitOfWork = unitOfWork;
        _repository = repository;
    }

    public async Task<ServiceResult<ClinicSettingsDto>> GetAsync(
        CancellationToken cancellationToken = default)
    {
        var all = await _unitOfWork.ClinicSettings.GetAllAsync(cancellationToken);

        return ServiceResult<ClinicSettingsDto>.Success(ToDto(all));
    }

    public async Task<ServiceResult<ClinicSettingsDto>> UpdateAsync(
        Guid adminUserId,
        UpdateClinicSettingsRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var timeZoneId = (request.TimeZoneId ?? string.Empty).Trim();

        if (!ClinicTime.TryFindTimeZone(timeZoneId, out _))
        {
            return Invalid("The time zone id is not recognised on this server.");
        }

        if (request.DefaultSlotMinutes is < 5 or > 120)
        {
            return Invalid("Default slot minutes must be between 5 and 120.");
        }

        if (request.CancelCutoffHours is < 0 or > 72)
        {
            return Invalid("Cancel cut-off hours must be between 0 and 72.");
        }

        if (request.ReminderLeadHours is < 1 or > 72)
        {
            return Invalid("Reminder lead hours must be between 1 and 72.");
        }

        if (request.MinimumBookingLeadHours is < 0 or > 72)
        {
            return Invalid("Minimum booking lead hours must be between 0 and 72.");
        }

        var desired = new Dictionary<string, string>
        {
            [ClinicSettingKeys.TimeZoneId] = timeZoneId,
            [ClinicSettingKeys.DefaultSlotMinutes] =
                request.DefaultSlotMinutes.ToString(CultureInfo.InvariantCulture),
            [ClinicSettingKeys.CancelCutoffHours] =
                request.CancelCutoffHours.ToString(CultureInfo.InvariantCulture),
            [ClinicSettingKeys.ReminderLeadHours] =
                request.ReminderLeadHours.ToString(CultureInfo.InvariantCulture),
            [ClinicSettingKeys.MinimumBookingLeadHours] =
                request.MinimumBookingLeadHours.ToString(CultureInfo.InvariantCulture)
        };

        var changes = new List<string>();

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var now = DateTime.UtcNow;

            var existing = (await _repository.GetSettingsForUpdateAsync(token))
                .ToDictionary(setting => setting.Key);

            foreach (var (key, value) in desired)
            {
                if (existing.TryGetValue(key, out var row))
                {
                    if (row.Value != value)
                    {
                        row.Value = value;
                        row.UpdatedAtUtc = now;
                        changes.Add($"{key}={value}");
                    }
                }
                else
                {
                    await _repository.AddSettingAsync(
                        new ClinicSetting
                        {
                            Key = key,
                            Value = value,
                            UpdatedAtUtc = now
                        },
                        token);

                    changes.Add($"{key}={value}");
                }
            }

            if (changes.Count > 0)
            {
                var details = string.Join(", ", changes);

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = adminUserId,
                        Action = "ClinicSettings.Updated",
                        EntityType = nameof(ClinicSetting),
                        EntityId = "*",
                        PatientProfileId = null,
                        OccurredAtUtc = now,
                        IpAddress = ipAddress,
                        Details = details.Length > 400 ? details[..400] : details
                    },
                    token);
            }

            return true;
        }, cancellationToken);

        var fresh = await _unitOfWork.ClinicSettings.GetAllAsync(cancellationToken);

        return ServiceResult<ClinicSettingsDto>.Success(ToDto(fresh));
    }

    private static ClinicSettingsDto ToDto(IReadOnlyDictionary<string, string> settings)
    {
        settings.TryGetValue(ClinicSettingKeys.TimeZoneId, out var timeZoneId);

        return new ClinicSettingsDto(
            string.IsNullOrWhiteSpace(timeZoneId) ? "Africa/Cairo" : timeZoneId,
            ReadInt(settings, ClinicSettingKeys.DefaultSlotMinutes, 30),
            ReadInt(settings, ClinicSettingKeys.CancelCutoffHours, 12),
            ReadInt(settings, ClinicSettingKeys.ReminderLeadHours, 24),
            ReadInt(settings, ClinicSettingKeys.MinimumBookingLeadHours, 2));
    }

    private static int ReadInt(
        IReadOnlyDictionary<string, string> settings,
        string key,
        int fallback)
    {
        return settings.TryGetValue(key, out var raw) &&
               int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
    }

    private static ServiceResult<ClinicSettingsDto> Invalid(string message) =>
        ServiceResult<ClinicSettingsDto>.Failure(
            ServiceError.ValidationFailed,
            message);
}
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;

namespace MediCare.Services.NotificationPreferences;

public sealed record NotificationPreferencesDto(
    bool EmailEnabled,
    bool SmsEnabled,
    bool InAppEnabled,
    bool SmsConsentGiven,
    DateTime? SmsConsentAtUtc,
    bool HasPhoneNumber);

public sealed class UpdateNotificationPreferencesRequest
{
    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; }
    public bool InAppEnabled { get; set; } = true;

    public bool? SmsConsent { get; set; }
}

public interface INotificationPreferenceService
{
    Task<ServiceResult<NotificationPreferencesDto>> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<NotificationPreferencesDto>> UpdateAsync(
        Guid userId,
        UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class NotificationPreferenceService : INotificationPreferenceService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationPreferenceRepository _repository;

    public NotificationPreferenceService(
        IUnitOfWork unitOfWork,
        INotificationPreferenceRepository repository)
    {
        _unitOfWork = unitOfWork;
        _repository = repository;
    }

    public async Task<ServiceResult<NotificationPreferencesDto>> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var preference = await _repository.GetForUpdateAsync(userId, cancellationToken);
        var phone = await _repository.GetPhoneNumberAsync(userId, cancellationToken);

        var dto = preference is null
            ? new NotificationPreferencesDto(
                true, false, true, false, null, HasPhone(phone))
            : Map(preference, phone);

        return ServiceResult<NotificationPreferencesDto>.Success(dto);
    }

    public async Task<ServiceResult<NotificationPreferencesDto>> UpdateAsync(
        Guid userId,
        UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken = default)
    {
        var phone = await _repository.GetPhoneNumberAsync(userId, cancellationToken);
        var existing = await _repository.GetForUpdateAsync(userId, cancellationToken);
        var preference = existing ?? new NotificationPreference { UserId = userId };

        DateTime? consentAt = preference.SmsConsentAtUtc;

        if (request.SmsEnabled)
        {
            if (!HasPhone(phone))
            {
                return Invalid("Add a phone number to your profile before enabling SMS.");
            }

            if (consentAt is null)
            {
                if (request.SmsConsent != true)
                {
                    return Invalid("Explicit consent is required to enable SMS notifications.");
                }

                consentAt = DateTime.UtcNow;
            }
        }
        else
        {
            consentAt = null;
        }

        preference.EmailEnabled = request.EmailEnabled;
        preference.SmsEnabled = request.SmsEnabled;
        preference.InAppEnabled = request.InAppEnabled;
        preference.SmsConsentAtUtc = consentAt;

        if (existing is null)
        {
            await _repository.AddAsync(preference, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceResult<NotificationPreferencesDto>.Success(Map(preference, phone));
    }

    private static bool HasPhone(string? phone) => !string.IsNullOrWhiteSpace(phone);

    private static NotificationPreferencesDto Map(
        NotificationPreference preference,
        string? phone)
    {
        return new NotificationPreferencesDto(
            preference.EmailEnabled,
            preference.SmsEnabled,
            preference.InAppEnabled,
            preference.SmsConsentAtUtc.HasValue,
            preference.SmsConsentAtUtc,
            HasPhone(phone));
    }

    private static ServiceResult<NotificationPreferencesDto> Invalid(string message) =>
        ServiceResult<NotificationPreferencesDto>.Failure(
            ServiceError.ValidationFailed,
            message);
}
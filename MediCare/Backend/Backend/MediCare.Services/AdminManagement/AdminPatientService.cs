using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Services.AdminManagement;

public interface IAdminPatientService
{
    Task<ServiceResult<PagedResult<AdminPatientDto>>> GetPatientsAsync(
        bool? isActive,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminPatientDto>> GetPatientAsync(
        Guid patientProfileId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PatientActivationResultDto>> DeactivateAsync(
        Guid adminUserId,
        Guid patientProfileId,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PatientActivationResultDto>> ActivateAsync(
        Guid adminUserId,
        Guid patientProfileId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}

public sealed class AdminPatientService : IAdminPatientService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAdminManagementRepository _repository;

    public AdminPatientService(
        IUnitOfWork unitOfWork,
        IAdminManagementRepository repository)
    {
        _unitOfWork = unitOfWork;
        _repository = repository;
    }

    public async Task<ServiceResult<PagedResult<AdminPatientDto>>> GetPatientsAsync(
        bool? isActive,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var term = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();

        if (term is { Length: > 100 })
        {
            term = term[..100];
        }

        var (items, totalCount) = await _repository.SearchPatientsAsync(
            isActive,
            term,
            page,
            pageSize,
            DateTime.UtcNow,
            cancellationToken);

        var dtos = items.Select(MapToDto).ToList();

        return ServiceResult<PagedResult<AdminPatientDto>>.Success(
            new PagedResult<AdminPatientDto>(dtos, page, pageSize, totalCount));
    }

    public async Task<ServiceResult<AdminPatientDto>> GetPatientAsync(
        Guid patientProfileId,
        CancellationToken cancellationToken = default)
    {
        var row = await _repository.GetPatientAsync(
            patientProfileId,
            DateTime.UtcNow,
            cancellationToken);

        if (row is null)
        {
            return ServiceResult<AdminPatientDto>.Failure(
                ServiceError.NotFound,
                "Patient was not found.");
        }

        return ServiceResult<AdminPatientDto>.Success(MapToDto(row));
    }

    public Task<ServiceResult<PatientActivationResultDto>> DeactivateAsync(
        Guid adminUserId,
        Guid patientProfileId,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var cleanReason = reason?.Trim();

        if (string.IsNullOrWhiteSpace(cleanReason) || cleanReason.Length < 3)
        {
            return Task.FromResult(
                ServiceResult<PatientActivationResultDto>.Failure(
                    ServiceError.ValidationFailed,
                    "A reason of at least 3 characters is required."));
        }

        if (cleanReason.Length > 300)
        {
            cleanReason = cleanReason[..300];
        }

        return SetActiveAsync(
            adminUserId,
            patientProfileId,
            false,
            cleanReason,
            ipAddress,
            cancellationToken);
    }

    public Task<ServiceResult<PatientActivationResultDto>> ActivateAsync(
        Guid adminUserId,
        Guid patientProfileId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        return SetActiveAsync(
            adminUserId,
            patientProfileId,
            true,
            null,
            ipAddress,
            cancellationToken);
    }

    private async Task<ServiceResult<PatientActivationResultDto>> SetActiveAsync(
        Guid adminUserId,
        Guid patientProfileId,
        bool targetActive,
        string? reason,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var profile = await _repository.GetPatientForUpdateAsync(
            patientProfileId,
            cancellationToken);

        if (profile is null)
        {
            return ServiceResult<PatientActivationResultDto>.Failure(
                ServiceError.NotFound,
                "Patient was not found.");
        }

        if (profile.User.IsActive == targetActive)
        {
            return ServiceResult<PatientActivationResultDto>.Failure(
                ServiceError.Conflict,
                targetActive
                    ? "The account is already active."
                    : "The account is already inactive.");
        }

        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                profile.User.IsActive = targetActive;

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = adminUserId,
                        Action = targetActive
                            ? "Patient.Activated"
                            : "Patient.Deactivated",
                        EntityType = nameof(PatientProfile),
                        EntityId = profile.Id.ToString(),
                        PatientProfileId = profile.Id,
                        OccurredAtUtc = DateTime.UtcNow,
                        IpAddress = ipAddress,
                        Details = reason
                    },
                    token);

                return true;
            }, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<PatientActivationResultDto>.Failure(
                ServiceError.Conflict,
                "The account was changed by another request. Refresh and try again.");
        }

        var row = await _repository.GetPatientAsync(
            profile.Id,
            DateTime.UtcNow,
            cancellationToken);

        return ServiceResult<PatientActivationResultDto>.Success(
            new PatientActivationResultDto(
                profile.Id,
                targetActive,
                row?.UpcomingActiveAppointments ?? 0));
    }

    private static AdminPatientDto MapToDto(AdminPatientRow row)
    {
        return new AdminPatientDto(
            row.PatientProfileId,
            row.UserId,
            row.FullName,
            row.Email,
            row.PhoneNumber,
            row.EmailConfirmed,
            row.IsActive,
            row.RegisteredAtUtc,
            row.DateOfBirth,
            row.Gender,
            row.TotalAppointments,
            row.UpcomingActiveAppointments);
    }
}
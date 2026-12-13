using System.Text.RegularExpressions;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Services.AdminManagement;

public interface IAdminSpecializationService
{
    Task<ServiceResult<IReadOnlyList<AdminSpecializationDto>>> GetAllAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminSpecializationDto>> GetAsync(
        Guid specializationId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminSpecializationDto>> CreateAsync(
        Guid adminUserId,
        SaveSpecializationRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminSpecializationDto>> UpdateAsync(
        Guid adminUserId,
        Guid specializationId,
        SaveSpecializationRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminSpecializationDto>> SetActiveAsync(
        Guid adminUserId,
        Guid specializationId,
        bool isActive,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<bool>> DeleteAsync(
        Guid adminUserId,
        Guid specializationId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}

public sealed class AdminSpecializationService : IAdminSpecializationService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAdminManagementRepository _repository;

    public AdminSpecializationService(
        IUnitOfWork unitOfWork,
        IAdminManagementRepository repository)
    {
        _unitOfWork = unitOfWork;
        _repository = repository;
    }

    public async Task<ServiceResult<IReadOnlyList<AdminSpecializationDto>>> GetAllAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var rows = await _repository.GetSpecializationsAsync(
            includeInactive,
            cancellationToken);

        return ServiceResult<IReadOnlyList<AdminSpecializationDto>>.Success(
            rows.Select(MapToDto).ToList());
    }

    public async Task<ServiceResult<AdminSpecializationDto>> GetAsync(
        Guid specializationId,
        CancellationToken cancellationToken = default)
    {
        var row = await _repository.GetSpecializationRowAsync(
            specializationId,
            cancellationToken);

        if (row is null)
        {
            return NotFound();
        }

        return ServiceResult<AdminSpecializationDto>.Success(MapToDto(row));
    }

    public async Task<ServiceResult<AdminSpecializationDto>> CreateAsync(
        Guid adminUserId,
        SaveSpecializationRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var (name, description, error) = Normalize(request);

        if (error is not null)
        {
            return ServiceResult<AdminSpecializationDto>.Failure(
                ServiceError.ValidationFailed,
                error);
        }

        if (await _repository.SpecializationNameExistsAsync(
                name,
                null,
                cancellationToken))
        {
            return DuplicateName();
        }

        var specialization = new Specialization
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = description,
            IsActive = true
        };

        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                await _repository.AddSpecializationAsync(specialization, token);

                await _unitOfWork.AuditLogs.AddAsync(
                    Audit(
                        adminUserId,
                        "Specialization.Created",
                        specialization.Id,
                        $"Created specialization '{name}'.",
                        ipAddress),
                    token);

                return true;
            }, cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            return DuplicateName();
        }

        var row = await _repository.GetSpecializationRowAsync(
            specialization.Id,
            cancellationToken);

        return ServiceResult<AdminSpecializationDto>.Success(MapToDto(row!));
    }

    public async Task<ServiceResult<AdminSpecializationDto>> UpdateAsync(
        Guid adminUserId,
        Guid specializationId,
        SaveSpecializationRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var (name, description, error) = Normalize(request);

        if (error is not null)
        {
            return ServiceResult<AdminSpecializationDto>.Failure(
                ServiceError.ValidationFailed,
                error);
        }

        var specialization = await _repository.GetSpecializationForUpdateAsync(
            specializationId,
            cancellationToken);

        if (specialization is null)
        {
            return NotFound();
        }

        if (await _repository.SpecializationNameExistsAsync(
                name,
                specializationId,
                cancellationToken))
        {
            return DuplicateName();
        }

        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                specialization.Name = name;
                specialization.Description = description;

                await _unitOfWork.AuditLogs.AddAsync(
                    Audit(
                        adminUserId,
                        "Specialization.Updated",
                        specialization.Id,
                        $"Updated specialization '{name}'.",
                        ipAddress),
                    token);

                return true;
            }, cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            return DuplicateName();
        }

        var row = await _repository.GetSpecializationRowAsync(
            specializationId,
            cancellationToken);

        return ServiceResult<AdminSpecializationDto>.Success(MapToDto(row!));
    }

    public async Task<ServiceResult<AdminSpecializationDto>> SetActiveAsync(
        Guid adminUserId,
        Guid specializationId,
        bool isActive,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var specialization = await _repository.GetSpecializationForUpdateAsync(
            specializationId,
            cancellationToken);

        if (specialization is null)
        {
            return NotFound();
        }

        if (specialization.IsActive == isActive)
        {
            return ServiceResult<AdminSpecializationDto>.Failure(
                ServiceError.Conflict,
                isActive
                    ? "The specialization is already active."
                    : "The specialization is already inactive.");
        }

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            specialization.IsActive = isActive;

            await _unitOfWork.AuditLogs.AddAsync(
                Audit(
                    adminUserId,
                    isActive
                        ? "Specialization.Activated"
                        : "Specialization.Deactivated",
                    specialization.Id,
                    $"Specialization '{specialization.Name}'.",
                    ipAddress),
                token);

            return true;
        }, cancellationToken);

        var row = await _repository.GetSpecializationRowAsync(
            specializationId,
            cancellationToken);

        return ServiceResult<AdminSpecializationDto>.Success(MapToDto(row!));
    }

    public async Task<ServiceResult<bool>> DeleteAsync(
        Guid adminUserId,
        Guid specializationId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var specialization = await _repository.GetSpecializationForUpdateAsync(
            specializationId,
            cancellationToken);

        if (specialization is null)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.NotFound,
                "Specialization was not found.");
        }

        var usedBy = await _repository.CountDoctorsUsingSpecializationAsync(
            specializationId,
            cancellationToken);

        if (usedBy > 0)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.Conflict,
                $"This specialization is used by {usedBy} doctor(s). Deactivate it instead of deleting it.");
        }

        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                _repository.RemoveSpecialization(specialization);

                await _unitOfWork.AuditLogs.AddAsync(
                    Audit(
                        adminUserId,
                        "Specialization.Deleted",
                        specialization.Id,
                        $"Deleted unused specialization '{specialization.Name}'.",
                        ipAddress),
                    token);

                return true;
            }, cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.Conflict,
                "The specialization could not be deleted because it is referenced by other data. Deactivate it instead.");
        }

        return ServiceResult<bool>.Success(true);
    }

    private static (string Name, string Description, string? Error) Normalize(
        SaveSpecializationRequest request)
    {
        var name = Regex.Replace((request.Name ?? string.Empty).Trim(), @"\s+", " ");
        var description = (request.Description ?? string.Empty).Trim();

        if (name.Length < 2 || name.Length > 100)
        {
            return (name, description, "Name must be between 2 and 100 characters.");
        }

        if (description.Length > 500)
        {
            return (name, description, "Description must not exceed 500 characters.");
        }

        return (name, description, null);
    }

    private static AuditLog Audit(
        Guid adminUserId,
        string action,
        Guid specializationId,
        string details,
        string? ipAddress)
    {
        return new AuditLog
        {
            ActorUserId = adminUserId,
            Action = action,
            EntityType = nameof(Specialization),
            EntityId = specializationId.ToString(),
            PatientProfileId = null,
            OccurredAtUtc = DateTime.UtcNow,
            IpAddress = ipAddress,
            Details = details.Length > 300 ? details[..300] : details
        };
    }

    private static ServiceResult<AdminSpecializationDto> NotFound() =>
        ServiceResult<AdminSpecializationDto>.Failure(
            ServiceError.NotFound,
            "Specialization was not found.");

    private static ServiceResult<AdminSpecializationDto> DuplicateName() =>
        ServiceResult<AdminSpecializationDto>.Failure(
            ServiceError.Conflict,
            "A specialization with this name already exists.");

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

    private static AdminSpecializationDto MapToDto(AdminSpecializationRow row)
    {
        return new AdminSpecializationDto(
            row.Id,
            row.Name,
            row.Description,
            row.IsActive,
            row.DoctorsCount);
    }
}
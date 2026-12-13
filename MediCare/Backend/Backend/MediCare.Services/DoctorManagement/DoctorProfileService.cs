using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Services.DoctorManagement;

public interface IDoctorProfileService
{
    Task<ServiceResult<DoctorProfileDto>> GetMyProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<DoctorProfileDto>> UpdateMyProfileAsync(
        Guid userId,
        UpdateDoctorProfileRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<DoctorProfileDto>> GetForAdminAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<DoctorProfileDto>> UpdateForAdminAsync(
        Guid adminUserId,
        Guid doctorProfileId,
        AdminUpdateDoctorProfileRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}

public sealed class DoctorProfileService : IDoctorProfileService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDoctorManagementRepository _repository;

    public DoctorProfileService(
        IUnitOfWork unitOfWork,
        IDoctorManagementRepository repository)
    {
        _unitOfWork = unitOfWork;
        _repository = repository;
    }

    public async Task<ServiceResult<DoctorProfileDto>> GetMyProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _repository.GetForUpdateByUserIdAsync(userId, cancellationToken);

        return doctor is null
            ? NotFound()
            : ServiceResult<DoctorProfileDto>.Success(MapFromEntity(doctor));
    }

    public async Task<ServiceResult<DoctorProfileDto>> UpdateMyProfileAsync(
        Guid userId,
        UpdateDoctorProfileRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _repository.GetForUpdateByUserIdAsync(userId, cancellationToken);

        if (doctor is null)
        {
            return NotFound();
        }

        return await ApplyAsync(userId, doctor, request, null, ipAddress, cancellationToken);
    }

    public async Task<ServiceResult<DoctorProfileDto>> GetForAdminAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _repository.GetForUpdateByIdAsync(doctorProfileId, cancellationToken);

        return doctor is null
            ? NotFound()
            : ServiceResult<DoctorProfileDto>.Success(MapFromEntity(doctor));
    }

    public async Task<ServiceResult<DoctorProfileDto>> UpdateForAdminAsync(
        Guid adminUserId,
        Guid doctorProfileId,
        AdminUpdateDoctorProfileRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _repository.GetForUpdateByIdAsync(doctorProfileId, cancellationToken);

        if (doctor is null)
        {
            return NotFound();
        }

        return await ApplyAsync(
            adminUserId,
            doctor,
            request,
            (request.LicenseNumber ?? string.Empty).Trim(),
            ipAddress,
            cancellationToken);
    }

    private async Task<ServiceResult<DoctorProfileDto>> ApplyAsync(
        Guid actorUserId,
        DoctorProfile doctor,
        UpdateDoctorProfileRequest request,
        string? newLicense,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var fullName = Clean(request.FullName);
        var phone = Clean(request.PhoneNumber);
        var city = Clean(request.City);
        var bio = Clean(request.Bio) ?? string.Empty;
        var fee = Math.Round(request.ConsultationFee, 2, MidpointRounding.AwayFromZero);
        var desiredIds = (request.SpecializationIds ?? new List<Guid>())
            .Distinct()
            .ToList();

        var error = Validate(fullName, phone, city, bio, fee, desiredIds.Count, newLicense);

        if (error is not null)
        {
            return Failure(ServiceError.ValidationFailed, error);
        }

        var specializations = await _repository.GetSpecializationsByIdsAsync(
            desiredIds,
            cancellationToken);

        var currentIds = doctor.Specializations
            .Select(link => link.SpecializationId)
            .ToHashSet();

        if (specializations.Count != desiredIds.Count ||
            specializations.Any(s => !s.IsActive && !currentIds.Contains(s.Id)))
        {
            return Failure(
                ServiceError.ValidationFailed,
                "One or more specializations are invalid or inactive.");
        }

        var licenseChanged = newLicense is not null &&
                             !Same(doctor.LicenseNumber, newLicense);

        if (licenseChanged &&
            await _repository.LicenseNumberExistsAsync(
                newLicense!,
                doctor.Id,
                cancellationToken))
        {
            return Failure(
                ServiceError.Conflict,
                "This license number is already used by another doctor.");
        }

        var changed = new List<string>();

        if (!Same(doctor.User.FullName, fullName)) changed.Add("FullName");
        if (!Same(doctor.User.PhoneNumber, phone)) changed.Add("PhoneNumber");
        if (!Same(doctor.City, city)) changed.Add("City");
        if (!Same(doctor.Bio, bio)) changed.Add("Bio");
        if (doctor.ConsultationFee != fee) changed.Add("ConsultationFee");
        if (!currentIds.SetEquals(desiredIds)) changed.Add("Specializations");
        if (licenseChanged) changed.Add("LicenseNumber");

        if (changed.Count == 0)
        {
            return ServiceResult<DoctorProfileDto>.Success(MapFromEntity(doctor));
        }

        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                if (changed.Contains("PhoneNumber"))
                {
                    doctor.User.PhoneNumberConfirmed = false;
                }

                doctor.User.FullName = fullName!;
                doctor.User.PhoneNumber = phone;
                doctor.City = city!;
                doctor.Bio = bio;
                doctor.ConsultationFee = fee;

                if (licenseChanged)
                {
                    doctor.LicenseNumber = newLicense!;
                }

                var desiredSet = desiredIds.ToHashSet();

                var toRemove = doctor.Specializations
                    .Where(link => !desiredSet.Contains(link.SpecializationId))
                    .ToList();

                _repository.RemoveSpecializationLinks(toRemove);

                foreach (var id in desiredSet.Where(id => !currentIds.Contains(id)))
                {
                    doctor.Specializations.Add(new DoctorSpecialization
                    {
                        DoctorProfileId = doctor.Id,
                        SpecializationId = id
                    });
                }

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = actorUserId,
                        Action = "DoctorProfile.Updated",
                        EntityType = nameof(DoctorProfile),
                        EntityId = doctor.Id.ToString(),
                        PatientProfileId = null,
                        OccurredAtUtc = DateTime.UtcNow,
                        IpAddress = ipAddress,
                        Details = "Updated fields: " + string.Join(", ", changed)
                    },
                    token);

                return true;
            }, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure(
                ServiceError.Conflict,
                "The profile was changed by another request. Refresh and try again.");
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            return Failure(
                ServiceError.Conflict,
                "This license number is already used by another doctor.");
        }

        return ServiceResult<DoctorProfileDto>.Success(
            MapDto(
                doctor,
                specializations
                    .OrderBy(s => s.Name)
                    .Select(s => new DoctorSpecializationItemDto(s.Id, s.Name, s.IsActive))
                    .ToList()));
    }

    private static string? Validate(
        string? fullName,
        string? phone,
        string? city,
        string bio,
        decimal fee,
        int specializationCount,
        string? newLicense)
    {
        if (fullName is null || fullName.Length < 2 || fullName.Length > 160)
            return "Full name must be between 2 and 160 characters.";

        if (phone is null || phone.Length < 5 || phone.Length > 30)
            return "Phone number must be between 5 and 30 characters.";

        if (city is null || city.Length < 2 || city.Length > 80)
            return "City must be between 2 and 80 characters.";

        if (bio.Length > 1000)
            return "Bio must not exceed 1000 characters.";

        if (fee < 0 || fee > 100000)
            return "Consultation fee must be between 0 and 100000.";

        if (specializationCount < 1 || specializationCount > 10)
            return "Choose between 1 and 10 specializations.";

        if (newLicense is not null && (newLicense.Length < 3 || newLicense.Length > 50))
            return "License number must be between 3 and 50 characters.";

        return null;
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static bool Same(string? a, string? b) =>
        string.Equals(a, b, StringComparison.Ordinal);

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

    private static DoctorProfileDto MapFromEntity(DoctorProfile doctor)
    {
        return MapDto(
            doctor,
            doctor.Specializations
                .Select(link => new DoctorSpecializationItemDto(
                    link.SpecializationId,
                    link.Specialization.Name,
                    link.Specialization.IsActive))
                .OrderBy(s => s.Name)
                .ToList());
    }

    private static DoctorProfileDto MapDto(
        DoctorProfile doctor,
        IReadOnlyList<DoctorSpecializationItemDto> specializations)
    {
        return new DoctorProfileDto(
            doctor.Id,
            doctor.User.FullName,
            doctor.User.Email ?? string.Empty,
            doctor.User.PhoneNumber,
            doctor.LicenseNumber,
            doctor.City,
            doctor.Bio,
            doctor.ConsultationFee,
            doctor.SlotMinutes,
            doctor.ApprovalStatus.ToString(),
            doctor.IsListed,
            specializations);
    }

    private static ServiceResult<DoctorProfileDto> NotFound() =>
        Failure(ServiceError.NotFound, "Doctor profile was not found.");

    private static ServiceResult<DoctorProfileDto> Failure(ServiceError error, string message) =>
        ServiceResult<DoctorProfileDto>.Failure(error, message);
}
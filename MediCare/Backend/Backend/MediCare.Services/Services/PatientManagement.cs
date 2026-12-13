using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using MediCare.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

public sealed class PatientProfileService : IPatientProfileService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPatientManagementRepository _repository;

    public PatientProfileService(
        IUnitOfWork unitOfWork,
        IPatientManagementRepository repository)
    {
        _unitOfWork = unitOfWork;
        _repository = repository;
    }


    public async Task<ServiceResult<PatientProfileDto>> GetMyProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var profile = await _repository.GetProfileForUpdateAsync(
            userId,
            cancellationToken);

        return profile is null
            ? ProfileNotFound<PatientProfileDto>()
            : ServiceResult<PatientProfileDto>.Success(MapProfile(profile));
    }

    public async Task<ServiceResult<PatientProfileDto>> UpdateMyProfileAsync(
        Guid userId,
        UpdatePatientProfileRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var profile = await _repository.GetProfileForUpdateAsync(
            userId,
            cancellationToken);

        if (profile is null)
        {
            return ProfileNotFound<PatientProfileDto>();
        }

        var fullName = Clean(request.FullName);
        var phone = Clean(request.PhoneNumber);
        var gender = Clean(request.Gender);
        var address = Clean(request.Address);
        var emergencyContact = Clean(request.EmergencyContact);
        var history = Clean(request.MedicalHistorySummary);

        var error = ValidateProfile(
            fullName,
            phone,
            request.DateOfBirth,
            gender,
            address,
            emergencyContact,
            history);

        if (error is not null)
        {
            return ServiceResult<PatientProfileDto>.Failure(
                ServiceError.ValidationFailed,
                error);
        }

        var changed = new List<string>();

        if (!Same(profile.User.FullName, fullName)) changed.Add("FullName");
        if (!Same(profile.User.PhoneNumber, phone)) changed.Add("PhoneNumber");
        if (profile.DateOfBirth != request.DateOfBirth) changed.Add("DateOfBirth");
        if (!Same(profile.Gender, gender)) changed.Add("Gender");
        if (!Same(profile.Address, address)) changed.Add("Address");
        if (!Same(profile.EmergencyContact, emergencyContact)) changed.Add("EmergencyContact");
        if (!Same(profile.MedicalHistorySummary, history)) changed.Add("MedicalHistorySummary");

        if (changed.Count == 0)
        {
            return ServiceResult<PatientProfileDto>.Success(MapProfile(profile));
        }

        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                if (changed.Contains("PhoneNumber"))
                {
                    profile.User.PhoneNumberConfirmed = false;
                }

                profile.User.FullName = fullName!;
                profile.User.PhoneNumber = phone;
                profile.DateOfBirth = request.DateOfBirth;
                profile.Gender = gender;
                profile.Address = address;
                profile.EmergencyContact = emergencyContact;
                profile.MedicalHistorySummary = history;

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = userId,
                        Action = "PatientProfile.Updated",
                        EntityType = nameof(PatientProfile),
                        EntityId = profile.Id.ToString(),
                        PatientProfileId = profile.Id,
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
            return ServiceResult<PatientProfileDto>.Failure(
                ServiceError.Conflict,
                "Your profile was changed by another request. Refresh and try again.");
        }

        return ServiceResult<PatientProfileDto>.Success(MapProfile(profile));
    }

    public async Task<ServiceResult<IReadOnlyList<PatientAllergyDto>>> GetMyAllergiesAsync(
        Guid userId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var profile = await _repository.GetProfileForUpdateAsync(
            userId,
            cancellationToken);

        if (profile is null)
        {
            return ProfileNotFound<IReadOnlyList<PatientAllergyDto>>();
        }

        var allergies = await _repository.GetAllergiesAsync(
            profile.Id,
            includeInactive,
            cancellationToken);

        return ServiceResult<IReadOnlyList<PatientAllergyDto>>.Success(
            allergies.Select(MapAllergy).ToList());
    }

    public async Task<ServiceResult<PatientAllergyDto>> AddAllergyAsync(
        Guid userId,
        SaveAllergyRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var profile = await _repository.GetProfileForUpdateAsync(
            userId,
            cancellationToken);

        if (profile is null)
        {
            return ProfileNotFound<PatientAllergyDto>();
        }

        var allergen = NormalizeAllergen(request.Allergen);
        var reaction = Clean(request.Reaction);
        var notes = Clean(request.Notes);

        var error = ValidateAllergy(allergen, reaction, notes);

        if (error is not null)
        {
            return ServiceResult<PatientAllergyDto>.Failure(
                ServiceError.ValidationFailed,
                error);
        }

        if (await _repository.ActiveAllergyExistsAsync(
                profile.Id,
                allergen,
                null,
                cancellationToken))
        {
            return DuplicateAllergy();
        }

        var allergy = new PatientAllergy
        {
            Id = Guid.NewGuid(),
            PatientProfileId = profile.Id,
            Allergen = allergen,
            Reaction = reaction,
            Notes = notes,
            IsActive = true,
            RecordedAtUtc = DateTime.UtcNow,
            ConfirmedAtUtc = null
        };

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await _repository.AddAllergyAsync(allergy, token);

            await _unitOfWork.AuditLogs.AddAsync(
                AllergyAudit(userId, "PatientAllergy.Added", profile.Id, allergy.Id, ipAddress),
                token);

            return true;
        }, cancellationToken);

        return ServiceResult<PatientAllergyDto>.Success(MapAllergy(allergy));
    }

    public async Task<ServiceResult<PatientAllergyDto>> UpdateAllergyAsync(
        Guid userId,
        Guid allergyId,
        UpdateAllergyRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var profile = await _repository.GetProfileForUpdateAsync(
            userId,
            cancellationToken);

        if (profile is null)
        {
            return ProfileNotFound<PatientAllergyDto>();
        }

        var allergy = await _repository.GetAllergyForUpdateAsync(
            profile.Id,
            allergyId,
            cancellationToken);

        if (allergy is null)
        {
            return AllergyNotFound<PatientAllergyDto>();
        }

        var allergen = NormalizeAllergen(request.Allergen);
        var reaction = Clean(request.Reaction);
        var notes = Clean(request.Notes);

        var error = ValidateAllergy(allergen, reaction, notes);

        if (error is not null)
        {
            return ServiceResult<PatientAllergyDto>.Failure(
                ServiceError.ValidationFailed,
                error);
        }

        if (request.IsActive &&
            await _repository.ActiveAllergyExistsAsync(
                profile.Id,
                allergen,
                allergy.Id,
                cancellationToken))
        {
            return DuplicateAllergy();
        }

        var clinicalChange =
            !Same(allergy.Allergen, allergen) ||
            !Same(allergy.Reaction, reaction);

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            allergy.Allergen = allergen;
            allergy.Reaction = reaction;
            allergy.Notes = notes;
            allergy.IsActive = request.IsActive;

            if (clinicalChange)
            {
                allergy.ConfirmedAtUtc = null;
            }

            await _unitOfWork.AuditLogs.AddAsync(
                AllergyAudit(userId, "PatientAllergy.Updated", profile.Id, allergy.Id, ipAddress),
                token);

            return true;
        }, cancellationToken);

        return ServiceResult<PatientAllergyDto>.Success(MapAllergy(allergy));
    }

    public async Task<ServiceResult<bool>> RemoveAllergyAsync(
        Guid userId,
        Guid allergyId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var profile = await _repository.GetProfileForUpdateAsync(
            userId,
            cancellationToken);

        if (profile is null)
        {
            return ProfileNotFound<bool>();
        }

        var allergy = await _repository.GetAllergyForUpdateAsync(
            profile.Id,
            allergyId,
            cancellationToken);

        if (allergy is null)
        {
            return AllergyNotFound<bool>();
        }

        if (!allergy.IsActive)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.Conflict,
                "This allergy is already removed.");
        }

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            allergy.IsActive = false;

            await _unitOfWork.AuditLogs.AddAsync(
                AllergyAudit(userId, "PatientAllergy.Removed", profile.Id, allergy.Id, ipAddress),
                token);

            return true;
        }, cancellationToken);

        return ServiceResult<bool>.Success(true);
    }



    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static string NormalizeAllergen(string? value)
    {
        return Regex.Replace((value ?? string.Empty).Trim(), @"\s+", " ");
    }

    private static bool Same(string? a, string? b)
    {
        return string.Equals(a, b, StringComparison.Ordinal);
    }

    private static string? ValidateProfile(
        string? fullName,
        string? phone,
        DateOnly? dateOfBirth,
        string? gender,
        string? address,
        string? emergencyContact,
        string? history)
    {
        if (fullName is null || fullName.Length < 2 || fullName.Length > 160)
        {
            return "Full name must be between 2 and 160 characters.";
        }

        if (phone is null || phone.Length < 5 || phone.Length > 30)
        {
            return "Phone number must be between 5 and 30 characters.";
        }

        if (dateOfBirth.HasValue)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            if (dateOfBirth.Value > today)
            {
                return "Date of birth cannot be in the future.";
            }

            if (dateOfBirth.Value < new DateOnly(1900, 1, 1))
            {
                return "Date of birth is not valid.";
            }
        }

        if (gender is { Length: > 30 }) return "Gender must not exceed 30 characters.";
        if (address is { Length: > 200 }) return "Address must not exceed 200 characters.";
        if (emergencyContact is { Length: > 120 }) return "Emergency contact must not exceed 120 characters.";
        if (history is { Length: > 2000 }) return "Medical history summary must not exceed 2000 characters.";

        return null;
    }

    private static string? ValidateAllergy(
        string allergen,
        string? reaction,
        string? notes)
    {
        if (allergen.Length < 2 || allergen.Length > 150)
        {
            return "Allergen must be between 2 and 150 characters.";
        }

        if (reaction is { Length: > 500 })
        {
            return "Reaction must not exceed 500 characters.";
        }

        if (notes is { Length: > 1000 })
        {
            return "Notes must not exceed 1000 characters.";
        }

        return null;
    }

    private static AuditLog AllergyAudit(
        Guid actorUserId,
        string action,
        Guid patientProfileId,
        Guid allergyId,
        string? ipAddress)
    {
        return new AuditLog
        {
            ActorUserId = actorUserId,
            Action = action,
            EntityType = nameof(PatientAllergy),
            EntityId = allergyId.ToString(),
            PatientProfileId = patientProfileId,
            OccurredAtUtc = DateTime.UtcNow,
            IpAddress = ipAddress,
            Details = null
        };
    }

    private static PatientProfileDto MapProfile(PatientProfile profile)
    {
        return new PatientProfileDto(
            profile.Id,
            profile.User.FullName,
            profile.User.Email ?? string.Empty,
            profile.User.PhoneNumber,
            profile.DateOfBirth,
            profile.Gender,
            profile.Address,
            profile.EmergencyContact,
            profile.MedicalHistorySummary,
            profile.User.EmailConfirmed,
            profile.User.CreatedAtUtc);
    }

    private static PatientAllergyDto MapAllergy(PatientAllergy allergy)
    {
        return new PatientAllergyDto(
            allergy.Id,
            allergy.Allergen,
            allergy.Reaction,
            allergy.Notes,
            allergy.IsActive,
            allergy.RecordedAtUtc,
            allergy.ConfirmedAtUtc);
    }

    private static ServiceResult<T> ProfileNotFound<T>() =>
        ServiceResult<T>.Failure(ServiceError.NotFound, "Patient profile was not found.");

    private static ServiceResult<T> AllergyNotFound<T>() =>
        ServiceResult<T>.Failure(ServiceError.NotFound, "Allergy was not found.");

    private static ServiceResult<PatientAllergyDto> DuplicateAllergy() =>
        ServiceResult<PatientAllergyDto>.Failure(
            ServiceError.Conflict,
            "This allergy is already in your active list.");
}

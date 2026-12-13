using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;
using MediCare.Services.Interfaces;
using MediCare.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Services.Services;

public sealed class PrescriptionService : IPrescriptionService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditLogService _auditLogService;

    public PrescriptionService(
        IUnitOfWork unitOfWork,
        IAuditLogService auditLogService)
    {
        _unitOfWork = unitOfWork;
        _auditLogService = auditLogService;
    }

    public async Task<ServiceResult<PrescriptionDto>> CreateAsync(
    Guid actorUserId,
    CreatePrescriptionRequest request,
    string? ipAddress,
    CancellationToken cancellationToken = default)
    {
        var validationError = ValidateItems(request.Items);
        if (validationError is not null)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.ValidationFailed,
                validationError);
        }

        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            actorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found for the current user.");
        }

        var record = await _unitOfWork.MedicalRecords.GetByIdAsync(
            request.MedicalRecordId,
            cancellationToken);

        if (record is null)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.NotFound,
                "Medical record was not found.");
        }

        if (record.DoctorProfileId != doctor.Id)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Forbidden,
                "You can only issue prescriptions for your own medical records.");
        }

        var existingPrescriptions =
            await _unitOfWork.Prescriptions.GetByMedicalRecordIdAsync(
                record.Id,
                cancellationToken);

        if (existingPrescriptions.Count > 0)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Conflict,
                "This medical record already has a prescription. Use supersede to amend it.");
        }

        Guid prescriptionId;

        try
        {
            prescriptionId = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;
                var newId = Guid.NewGuid();

                var prescription = new Prescription
                {
                    Id = newId,
                    MedicalRecordId = record.Id,
                    CreatedByDoctorId = doctor.Id,
                    SupersedesPrescriptionId = null,
                    Version = 1,
                    Status = PrescriptionStatus.Active,
                    Instructions = string.IsNullOrWhiteSpace(request.Instructions)
                        ? null
                        : request.Instructions.Trim(),
                    CreatedAtUtc = now,
                    Items = request.Items.Select(item => new PrescriptionItem
                    {
                        Id = Guid.NewGuid(),
                        PrescriptionId = newId,
                        MedicationName = item.MedicationName.Trim(),
                        Dosage = item.Dosage.Trim(),
                        Frequency = item.Frequency.Trim(),
                        DurationDays = item.DurationDays,
                        Instructions = string.IsNullOrWhiteSpace(item.Instructions)
                            ? null
                            : item.Instructions.Trim()
                    }).ToList()
                };

                await _unitOfWork.Prescriptions.AddAsync(prescription, ct);

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = actorUserId,
                        Action = "Prescription.Created",
                        EntityType = nameof(Prescription),
                        EntityId = newId.ToString(),
                        PatientProfileId = record.PatientProfileId,
                        OccurredAtUtc = now,
                        IpAddress = ipAddress,
                        Details = $"Issued prescription v1 with {prescription.Items.Count} item(s)."
                    },
                    ct);

                return newId;
            }, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlErrors.IsUniqueViolation(exception))
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Conflict,
                "This medical record already has a prescription. Use supersede to amend it.");
        }

        var created = await _unitOfWork.Prescriptions.GetDetailedByIdAsync(
            prescriptionId,
            cancellationToken);

        return ServiceResult<PrescriptionDto>.Success(MapToDto(created!));
    }

    public async Task<ServiceResult<PrescriptionDto>> SupersedeAsync(
    Guid actorUserId,
    Guid prescriptionId,
    SupersedePrescriptionRequest request,
    string? ipAddress,
    CancellationToken cancellationToken = default)
    {
        var validationError = ValidateItems(request.Items);
        if (validationError is not null)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.ValidationFailed,
                validationError);
        }

        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            actorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found for the current user.");
        }

        var existing = await _unitOfWork.Prescriptions.GetByIdAsync(
            prescriptionId,
            cancellationToken);

        if (existing is null)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.NotFound,
                "Prescription was not found.");
        }

        if (existing.CreatedByDoctorId != doctor.Id)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Forbidden,
                "Only the doctor who issued this prescription can supersede it.");
        }

        if (existing.Status != PrescriptionStatus.Active)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Conflict,
                "Only active prescriptions can be superseded.");
        }

        Guid newPrescriptionId;

        try
        {
            newPrescriptionId = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;
                var newId = Guid.NewGuid();
                var nextVersion = existing.Version + 1;

                existing.Status = PrescriptionStatus.Superseded;

                var replacement = new Prescription
                {
                    Id = newId,
                    MedicalRecordId = existing.MedicalRecordId,
                    CreatedByDoctorId = doctor.Id,
                    SupersedesPrescriptionId = existing.Id,
                    Version = nextVersion,
                    Status = PrescriptionStatus.Active,
                    Instructions = string.IsNullOrWhiteSpace(request.Instructions)
                        ? null
                        : request.Instructions.Trim(),
                    CreatedAtUtc = now,
                    Items = request.Items.Select(item => new PrescriptionItem
                    {
                        Id = Guid.NewGuid(),
                        PrescriptionId = newId,
                        MedicationName = item.MedicationName.Trim(),
                        Dosage = item.Dosage.Trim(),
                        Frequency = item.Frequency.Trim(),
                        DurationDays = item.DurationDays,
                        Instructions = string.IsNullOrWhiteSpace(item.Instructions)
                            ? null
                            : item.Instructions.Trim()
                    }).ToList()
                };

                await _unitOfWork.Prescriptions.AddAsync(replacement, ct);

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = actorUserId,
                        Action = "Prescription.Superseded",
                        EntityType = nameof(Prescription),
                        EntityId = newId.ToString(),
                        PatientProfileId = existing.MedicalRecord.PatientProfileId,
                        OccurredAtUtc = now,
                        IpAddress = ipAddress,
                        Details = $"Superseded prescription {existing.Id} with v{nextVersion}."
                    },
                    ct);

                return newId;
            }, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlErrors.IsUniqueViolation(exception))
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Conflict,
                "This prescription was already amended by another request. Reload and try again.");
        }

        var updated = await _unitOfWork.Prescriptions.GetDetailedByIdAsync(
            newPrescriptionId,
            cancellationToken);

        return ServiceResult<PrescriptionDto>.Success(MapToDto(updated!));
    }

    public async Task<ServiceResult<PrescriptionDto>> CancelAsync(
        Guid actorUserId,
        Guid prescriptionId,
        CancelPrescriptionRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.ValidationFailed,
                "Cancellation reason is required.");
        }

        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            actorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found for the current user.");
        }

        var existing = await _unitOfWork.Prescriptions.GetByIdAsync(
            prescriptionId,
            cancellationToken);

        if (existing is null)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.NotFound,
                "Prescription was not found.");
        }

        if (existing.CreatedByDoctorId != doctor.Id)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Forbidden,
                "Only the doctor who issued this prescription can cancel it.");
        }

        if (existing.Status != PrescriptionStatus.Active)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Conflict,
                "Only active prescriptions can be cancelled.");
        }

        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var now = DateTime.UtcNow;

            existing.Status = PrescriptionStatus.Cancelled;
            existing.CancellationReason = request.Reason.Trim();

            await _unitOfWork.AuditLogs.AddAsync(
                new AuditLog
                {
                    ActorUserId = actorUserId,
                    Action = "Prescription.Cancelled",
                    EntityType = nameof(Prescription),
                    EntityId = existing.Id.ToString(),
                    PatientProfileId = existing.MedicalRecord.PatientProfileId,
                    OccurredAtUtc = now,
                    IpAddress = ipAddress,
                    Details = $"Cancelled prescription v{existing.Version}."
                },
                ct);

            return true;
        }, cancellationToken);

        var cancelled = await _unitOfWork.Prescriptions.GetDetailedByIdAsync(
            prescriptionId,
            cancellationToken);

        return ServiceResult<PrescriptionDto>.Success(MapToDto(cancelled!));
    }

    public async Task<ServiceResult<PrescriptionDto>> GetByIdAsync(
        Guid actorUserId,
        string actorRole,
        Guid prescriptionId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var prescription = await _unitOfWork.Prescriptions.GetDetailedByIdAsync(
            prescriptionId,
            cancellationToken);

        if (prescription is null)
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.NotFound,
                "Prescription was not found.");
        }

        var patientProfileId = prescription.MedicalRecord.PatientProfileId;

        if (string.Equals(actorRole, "Patient", StringComparison.OrdinalIgnoreCase))
        {
            var patient = await _unitOfWork.Patients.GetByUserIdAsync(
                actorUserId,
                cancellationToken);

            if (patient is null || patient.Id != patientProfileId)
            {
                return ServiceResult<PrescriptionDto>.Failure(
                    ServiceError.Forbidden,
                    "You are not authorized to view this prescription.");
            }
        }
        else if (string.Equals(actorRole, "Doctor", StringComparison.OrdinalIgnoreCase))
        {
            var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
                actorUserId,
                cancellationToken);

            if (doctor is null)
            {
                return ServiceResult<PrescriptionDto>.Failure(
                    ServiceError.Forbidden,
                    "Doctor profile was not found.");
            }

            if (doctor.Id != prescription.CreatedByDoctorId)
            {
                var hasRelationship = await _unitOfWork.MedicalRecords
                    .HasDoctorPatientRelationshipAsync(
                        doctor.Id,
                        patientProfileId,
                        cancellationToken);

                if (!hasRelationship)
                {
                    return ServiceResult<PrescriptionDto>.Failure(
                        ServiceError.Forbidden,
                        "You do not have an active care relationship with this patient.");
                }
            }
        }
        else
        {
            return ServiceResult<PrescriptionDto>.Failure(
                ServiceError.Forbidden, "Access denied.");
        }

        await _auditLogService.LogAsync(
            actorUserId,
            "Prescription.Viewed",
            nameof(Prescription),
            prescription.Id.ToString(),
            patientProfileId,
            ipAddress,
            null,
            cancellationToken);

        return ServiceResult<PrescriptionDto>.Success(MapToDto(prescription));
    }

    public async Task<ServiceResult<PagedResultDto<PrescriptionDto>>> GetMyPrescriptionsAsync(
        Guid patientUserId,
        PrescriptionStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var patient = await _unitOfWork.Patients.GetByUserIdAsync(
            patientUserId,
            cancellationToken);

        if (patient is null)
        {
            return ServiceResult<PagedResultDto<PrescriptionDto>>.Failure(
                ServiceError.NotFound,
                "Patient profile was not found.");
        }

        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = Math.Clamp(pageSize, 1, 50);

        var (items, totalCount) = await _unitOfWork.Prescriptions.GetForPatientAsync(
            patient.Id,
            status,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);

        var dtos = items.Select(MapToDto).ToList();

        return ServiceResult<PagedResultDto<PrescriptionDto>>.Success(
            new PagedResultDto<PrescriptionDto>(
                dtos,
                totalCount,
                normalizedPage,
                normalizedPageSize));
    }

    public async Task<ServiceResult<PagedResultDto<PrescriptionDto>>> GetDoctorPrescriptionsAsync(
        Guid doctorUserId,
        Guid? patientProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            doctorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<PagedResultDto<PrescriptionDto>>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found.");
        }

        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = Math.Clamp(pageSize, 1, 50);

        var (items, totalCount) = await _unitOfWork.Prescriptions.GetForDoctorAsync(
            doctor.Id,
            patientProfileId,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);

        var dtos = items.Select(MapToDto).ToList();

        return ServiceResult<PagedResultDto<PrescriptionDto>>.Success(
            new PagedResultDto<PrescriptionDto>(
                dtos,
                totalCount,
                normalizedPage,
                normalizedPageSize));
    }

    private static string? ValidateItems(IReadOnlyList<PrescriptionItemRequest>? items)
    {
        if (items is null || items.Count == 0)
        {
            return "At least one medication item is required.";
        }

        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.MedicationName) ||
                string.IsNullOrWhiteSpace(item.Dosage) ||
                string.IsNullOrWhiteSpace(item.Frequency))
            {
                return "Each medication item must include medication name, dosage, and frequency.";
            }

            if (item.DurationDays <= 0)
            {
                return "Duration days must be greater than zero.";
            }
        }

        return null;
    }

    private static PrescriptionDto MapToDto(Prescription prescription)
    {
        return new PrescriptionDto(
            prescription.Id,
            prescription.MedicalRecordId,
            prescription.MedicalRecord.PatientProfileId,
            prescription.MedicalRecord?.Patient?.User?.FullName ?? "Unknown",
            prescription.CreatedByDoctorId,
            prescription.CreatedByDoctor?.User?.FullName ?? "Unknown",
            prescription.SupersedesPrescriptionId,
            prescription.Version,
            prescription.Status,
            prescription.Instructions,
            prescription.CancellationReason,
            prescription.CreatedAtUtc,
            prescription.Items.Select(i => new PrescriptionItemDto(
                i.Id,
                i.MedicationName,
                i.Dosage,
                i.Frequency,
                i.DurationDays,
                i.Instructions)).ToList());
    }
}
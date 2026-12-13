using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;
using MediCare.Services.Interfaces;
using MediCare.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Services.Services;

public sealed class MedicalRecordService : IMedicalRecordService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditLogService _auditLogService;

    public MedicalRecordService(
        IUnitOfWork unitOfWork,
        IAuditLogService auditLogService)
    {
        _unitOfWork = unitOfWork;
        _auditLogService = auditLogService;
    }

    public async Task<ServiceResult<MedicalRecordDetailsDto>> CreateAsync(
        Guid actorUserId,
        CreateMedicalRecordRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Symptoms) ||
            string.IsNullOrWhiteSpace(request.Diagnosis) ||
            string.IsNullOrWhiteSpace(request.TreatmentNotes))
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.ValidationFailed,
                "Symptoms, diagnosis, and treatment notes are required.");
        }

        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            actorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found for the current user.");
        }

        var appointment = await _unitOfWork.Appointments.GetByIdAsync(
            request.AppointmentId,
            cancellationToken);

        if (appointment is null)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.NotFound,
                "Appointment was not found.");
        }

        if (appointment.DoctorProfileId != doctor.Id)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Forbidden,
                "You can only create a medical record for your own appointments.");
        }

        if (appointment.Status != AppointmentStatus.Confirmed &&
            appointment.Status != AppointmentStatus.Completed)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Conflict,
                "Medical records can only be created for confirmed or completed appointments.");
        }
        if (appointment.StartUtc > DateTime.UtcNow)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Conflict,
                "A medical record cannot be created before the appointment starts.");
        }

        var existingRecord = await _unitOfWork.MedicalRecords.GetByAppointmentIdAsync(
            request.AppointmentId,
            cancellationToken);

        if (existingRecord is not null)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Conflict,
                "A medical record already exists for this appointment.");
        }
        Guid recordId;

        try
        {
            recordId = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                // Serialize medical-record completion with cancellation/no-show/reschedule
                // transitions for this doctor, then validate the latest appointment state.
                await _unitOfWork.AcquireDoctorLockAsync(doctor.Id, ct);
                var appointmentStillExists =
                    await _unitOfWork.Appointments.ReloadAsync(appointment, ct);

                if (!appointmentStillExists ||
                    appointment.DoctorProfileId != doctor.Id ||
                    (appointment.Status != AppointmentStatus.Confirmed &&
                     appointment.Status != AppointmentStatus.Completed) ||
                    appointment.StartUtc > DateTime.UtcNow)
                {
                    throw new DbUpdateConcurrencyException(
                        "The appointment changed before its medical record could be saved.");
                }

                var now = DateTime.UtcNow;

                var record = new MedicalRecord
                {
                    Id = Guid.NewGuid(),
                    AppointmentId = appointment.Id,
                    PatientProfileId = appointment.PatientProfileId,
                    DoctorProfileId = doctor.Id,
                    Symptoms = request.Symptoms.Trim(),
                    Diagnosis = request.Diagnosis.Trim(),
                    TreatmentNotes = request.TreatmentNotes.Trim(),
                    CurrentRevision = 1,
                    CreatedAtUtc = now
                };

                await _unitOfWork.MedicalRecords.AddAsync(record, ct);

                
                await _unitOfWork.MedicalRecords.AddRevisionAsync(
                    new MedicalRecordRevision
                    {
                        Id = Guid.NewGuid(),
                        MedicalRecordId = record.Id,
                        EditedByUserId = actorUserId,
                        RevisionNumber = 1,
                        Symptoms = record.Symptoms,
                        Diagnosis = record.Diagnosis,
                        TreatmentNotes = record.TreatmentNotes,
                        EditedAtUtc = now
                    },
                    ct);

               
                if (appointment.Status == AppointmentStatus.Confirmed)
                {
                    appointment.Status = AppointmentStatus.Completed;
                }

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = actorUserId,
                        Action = "MedicalRecord.Created",
                        EntityType = nameof(MedicalRecord),
                        EntityId = record.Id.ToString(),
                        PatientProfileId = record.PatientProfileId,
                        OccurredAtUtc = now,
                        IpAddress = ipAddress,
                        Details = $"Created medical record for appointment {appointment.Id}."
                    },
                    ct);

                return record.Id;
            }, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Conflict,
                "The appointment was changed by another request. Refresh and try again.");
        }
        catch (DbUpdateException exception)
            when (SqlErrors.IsUniqueViolation(exception))
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Conflict,
                "A medical record already exists for this appointment.");
        }

        var createdRecord = await _unitOfWork.MedicalRecords.GetDetailedByIdAsync(
            recordId,
            cancellationToken);

        return ServiceResult<MedicalRecordDetailsDto>.Success(
            MapToDetailsDto(createdRecord!));
    }

    public async Task<ServiceResult<MedicalRecordDetailsDto>> UpdateAsync(
    Guid actorUserId,
    Guid recordId,
    UpdateMedicalRecordRequest request,
    string? ipAddress,
    CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Symptoms) ||
            string.IsNullOrWhiteSpace(request.Diagnosis) ||
            string.IsNullOrWhiteSpace(request.TreatmentNotes))
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.ValidationFailed,
                "Symptoms, diagnosis, and treatment notes are required.");
        }

        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            actorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found for the current user.");
        }

        var record = await _unitOfWork.MedicalRecords.GetByIdAsync(
            recordId,
            cancellationToken);

        if (record is null)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.NotFound,
                "Medical record was not found.");
        }

        if (record.DoctorProfileId != doctor.Id)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Forbidden,
                "Only the doctor who created this medical record can update it.");
        }

        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;

                record.Symptoms = request.Symptoms.Trim();
                record.Diagnosis = request.Diagnosis.Trim();
                record.TreatmentNotes = request.TreatmentNotes.Trim();
                record.CurrentRevision += 1;
                record.UpdatedAtUtc = now;

                await _unitOfWork.MedicalRecords.AddRevisionAsync(
                    new MedicalRecordRevision
                    {
                        Id = Guid.NewGuid(),
                        MedicalRecordId = record.Id,
                        EditedByUserId = actorUserId,
                        RevisionNumber = record.CurrentRevision,
                        Symptoms = record.Symptoms,
                        Diagnosis = record.Diagnosis,
                        TreatmentNotes = record.TreatmentNotes,
                        EditedAtUtc = now
                    },
                    ct);

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = actorUserId,
                        Action = "MedicalRecord.Updated",
                        EntityType = nameof(MedicalRecord),
                        EntityId = record.Id.ToString(),
                        PatientProfileId = record.PatientProfileId,
                        OccurredAtUtc = now,
                        IpAddress = ipAddress,
                        Details = $"Updated medical record to revision {record.CurrentRevision}."
                    },
                    ct);

                return true;
            }, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlErrors.IsUniqueViolation(exception))
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Conflict,
                "The record was modified by another request. Reload and try again.");
        }

        var updatedRecord = await _unitOfWork.MedicalRecords.GetDetailedByIdAsync(
            recordId,
            cancellationToken);

        return ServiceResult<MedicalRecordDetailsDto>.Success(
            MapToDetailsDto(updatedRecord!));
    }

    public async Task<ServiceResult<MedicalRecordDetailsDto>> GetByIdAsync(
    Guid actorUserId,
    string actorRole,
    Guid recordId,
    string? ipAddress,
    CancellationToken cancellationToken = default)
    {
        var record = await _unitOfWork.MedicalRecords.GetDetailedByIdAsync(
            recordId,
            cancellationToken);

        if (record is null)
        {
            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.NotFound,
                "Medical record was not found.");
        }

        var allowed = false;

        if (string.Equals(actorRole, "Patient", StringComparison.OrdinalIgnoreCase))
        {
            var patient = await _unitOfWork.Patients.GetByUserIdAsync(
                actorUserId,
                cancellationToken);

            allowed = patient is not null &&
                      patient.Id == record.PatientProfileId;
        }
        else if (string.Equals(actorRole, "Doctor", StringComparison.OrdinalIgnoreCase))
        {
            var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
                actorUserId,
                cancellationToken);

            if (doctor is not null)
            {
                allowed = doctor.Id == record.DoctorProfileId ||
                          await _unitOfWork.MedicalRecords
                              .HasDoctorPatientRelationshipAsync(
                                  doctor.Id,
                                  record.PatientProfileId,
                                  cancellationToken);
            }
        }

        if (!allowed)
        {
            await _auditLogService.LogAsync(
                actorUserId,
                "MedicalRecord.AccessDenied",
                nameof(MedicalRecord),
                record.Id.ToString(),
                record.PatientProfileId,
                ipAddress,
                null,
                cancellationToken);

            return ServiceResult<MedicalRecordDetailsDto>.Failure(
                ServiceError.Forbidden,
                "You are not authorized to view this medical record.");
        }

        await _auditLogService.LogAsync(
            actorUserId,
            "MedicalRecord.Viewed",
            nameof(MedicalRecord),
            record.Id.ToString(),
            record.PatientProfileId,
            ipAddress,
            null,
            cancellationToken);

        return ServiceResult<MedicalRecordDetailsDto>.Success(
            MapToDetailsDto(record));
    }

    public async Task<ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>> GetMyRecordsAsync(
        Guid patientUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var patient = await _unitOfWork.Patients.GetByUserIdAsync(
            patientUserId,
            cancellationToken);

        if (patient is null)
        {
            return ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>.Failure(
                ServiceError.NotFound,
                "Patient profile was not found.");
        }

        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = Math.Clamp(pageSize, 1, 50);

        var (items, totalCount) = await _unitOfWork.MedicalRecords.GetForPatientAsync(
            patient.Id,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);

        var summaries = items.Select(MapToSummaryDto).ToList();

        return ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>.Success(
            new PagedResultDto<MedicalRecordSummaryDto>(
                summaries,
                totalCount,
                normalizedPage,
                normalizedPageSize));
    }

    public async Task<ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>> GetDoctorRecordsAsync(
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
            return ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found.");
        }

        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = Math.Clamp(pageSize, 1, 50);

        var (items, totalCount) = await _unitOfWork.MedicalRecords.GetForDoctorAsync(
            doctor.Id,
            patientProfileId,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);

        var summaries = items.Select(MapToSummaryDto).ToList();

        return ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>.Success(
            new PagedResultDto<MedicalRecordSummaryDto>(
                summaries,
                totalCount,
                normalizedPage,
                normalizedPageSize));
    }

    public async Task<ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>> GetPatientRecordsForDoctorAsync(
        Guid doctorUserId,
        Guid patientProfileId,
        int page,
        int pageSize,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            doctorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found.");
        }

        var hasRelationship = await _unitOfWork.MedicalRecords
            .HasDoctorPatientRelationshipAsync(
                doctor.Id,
                patientProfileId,
                cancellationToken);

        if (!hasRelationship)
        {
            return ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>.Failure(
                ServiceError.Forbidden,
                "You do not have an active or past appointment relationship with this patient.");
        }

        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = Math.Clamp(pageSize, 1, 50);

        var (items, totalCount) = await _unitOfWork.MedicalRecords.GetForPatientAsync(
            patientProfileId,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);

        await _auditLogService.LogAsync(
            doctorUserId,
            "MedicalRecord.PatientHistoryViewed",
            nameof(PatientProfile),
            patientProfileId.ToString(),
            patientProfileId,
            ipAddress,
            null,
            cancellationToken);

        var summaries = items.Select(MapToSummaryDto).ToList();

        return ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>.Success(
            new PagedResultDto<MedicalRecordSummaryDto>(
                summaries,
                totalCount,
                normalizedPage,
                normalizedPageSize));
    }

    private static MedicalRecordSummaryDto MapToSummaryDto(MedicalRecord record)
    {
        return new MedicalRecordSummaryDto(
            record.Id,
            record.AppointmentId,
            record.PatientProfileId,
            record.Patient?.User?.FullName ?? "Unknown",
            record.DoctorProfileId,
            record.Doctor?.User?.FullName ?? "Unknown",
            record.Diagnosis,
            record.CurrentRevision,
            record.CreatedAtUtc,
            record.UpdatedAtUtc);
    }

    private static MedicalRecordDetailsDto MapToDetailsDto(MedicalRecord record)
    {
        var patientName = record.Patient?.User?.FullName ?? "Unknown";
        var doctorName = record.Doctor?.User?.FullName ?? "Unknown";

        var revisions = record.Revisions
            .OrderByDescending(rev => rev.RevisionNumber)
            .Select(rev => new MedicalRecordRevisionDto(
                rev.Id,
                rev.RevisionNumber,
                rev.Symptoms,
                rev.Diagnosis,
                rev.TreatmentNotes,
                rev.EditedByUserId,
                rev.EditedByUser?.FullName ?? "Unknown",
                rev.EditedAtUtc))
            .ToList();

        var prescriptions = record.Prescriptions
            .OrderByDescending(p => p.Version)
            .Select(p => new PrescriptionDto(
                p.Id,
                p.MedicalRecordId,
                record.PatientProfileId,
                patientName,
                p.CreatedByDoctorId,
                doctorName,
                p.SupersedesPrescriptionId,
                p.Version,
                p.Status,
                p.Instructions,
                p.CancellationReason,
                p.CreatedAtUtc,
                p.Items.Select(i => new PrescriptionItemDto(
                    i.Id,
                    i.MedicationName,
                    i.Dosage,
                    i.Frequency,
                    i.DurationDays,
                    i.Instructions)).ToList()))
            .ToList();

        var documents = record.Documents
            .Where(d => !d.IsDeleted)
            .OrderByDescending(d => d.UploadedAtUtc)
            .Select(d => new MedicalDocumentDto(
                d.Id,
                d.PatientProfileId,
                d.MedicalRecordId,
                d.UploadedByUserId,
                d.UploadedByUser?.FullName ?? "Unknown",
                d.OriginalFileName,
                d.ContentType,
                d.SizeBytes,
                d.Sha256,
                d.UploadedAtUtc))
            .ToList();

        return new MedicalRecordDetailsDto(
            record.Id,
            record.AppointmentId,
            record.PatientProfileId,
            patientName,
            record.DoctorProfileId,
            doctorName,
            record.Symptoms,
            record.Diagnosis,
            record.TreatmentNotes,
            record.CurrentRevision,
            record.CreatedAtUtc,
            record.UpdatedAtUtc,
            revisions,
            prescriptions,
            documents);
    }
}
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;

namespace MediCare.Services.Interfaces;

public interface IMedicalRecordService
{
    Task<ServiceResult<MedicalRecordDetailsDto>> CreateAsync(
        Guid actorUserId,
        CreateMedicalRecordRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<MedicalRecordDetailsDto>> UpdateAsync(
        Guid actorUserId,
        Guid recordId,
        UpdateMedicalRecordRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<MedicalRecordDetailsDto>> GetByIdAsync(
        Guid actorUserId,
        string actorRole,
        Guid recordId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>> GetMyRecordsAsync(
        Guid patientUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>> GetDoctorRecordsAsync(
        Guid doctorUserId,
        Guid? patientProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<MedicalRecordSummaryDto>>> GetPatientRecordsForDoctorAsync(
        Guid doctorUserId,
        Guid patientProfileId,
        int page,
        int pageSize,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
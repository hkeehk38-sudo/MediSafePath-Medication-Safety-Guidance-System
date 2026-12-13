using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;

namespace MediCare.Services.Interfaces;

public interface IPrescriptionService
{
    Task<ServiceResult<PrescriptionDto>> CreateAsync(
        Guid actorUserId,
        CreatePrescriptionRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PrescriptionDto>> SupersedeAsync(
        Guid actorUserId,
        Guid prescriptionId,
        SupersedePrescriptionRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PrescriptionDto>> CancelAsync(
        Guid actorUserId,
        Guid prescriptionId,
        CancelPrescriptionRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PrescriptionDto>> GetByIdAsync(
        Guid actorUserId,
        string actorRole,
        Guid prescriptionId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<PrescriptionDto>>> GetMyPrescriptionsAsync(
        Guid patientUserId,
        PrescriptionStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<PrescriptionDto>>> GetDoctorPrescriptionsAsync(
        Guid doctorUserId,
        Guid? patientProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
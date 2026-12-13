using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;

namespace MediCare.Services.Interfaces;

public interface IMedicalDocumentService
{
    Task<ServiceResult<MedicalDocumentDto>> UploadAsync(
        Guid actorUserId,
        string actorRole,
        Guid patientProfileId,
        Guid? medicalRecordId,
        Stream fileStream,
        string originalFileName,
        string contentType,
        long sizeBytes,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<MedicalDocumentDto>>> GetPatientDocumentsAsync(
        Guid actorUserId,
        string actorRole,
        Guid patientProfileId,
        Guid? medicalRecordId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<DocumentDownloadDto>> DownloadAsync(
        Guid actorUserId,
        string actorRole,
        Guid documentId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<bool>> DeleteAsync(
        Guid actorUserId,
        string actorRole,
        Guid documentId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
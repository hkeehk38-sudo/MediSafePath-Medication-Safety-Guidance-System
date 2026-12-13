using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.Auth;
using MediCare.Services.DTOs.Doctors;

namespace MediCare.Services.Interfaces;

public interface IDoctorCertificateService
{
    Task<ServiceResult<RegistrationResponse>> RegisterDoctorWithCertificatesAsync(
        RegisterDoctorRequest registrationRequest,
        CertificateFileInput graduationCertificate,
        CertificateFileInput professionalCertificate,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<DoctorCertificateDto>> UploadAsync(
        Guid doctorUserId,
        DoctorCertificateType certificateType,
        Stream fileStream,
        string originalFileName,
        string contentType,
        long sizeBytes,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<DoctorCertificateDto>>> GetMyCertificatesAsync(
        Guid doctorUserId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<DoctorCertificateDto>>> GetDoctorCertificatesAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CertificateDownloadDto>> DownloadAsync(
        Guid actorUserId,
        string actorRole,
        Guid certificateId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<DoctorCertificateDto>> ReviewAsync(
        Guid adminUserId,
        Guid certificateId,
        bool isApproved,
        string? notes,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<bool>> DeleteAsync(
        Guid doctorUserId,
        Guid certificateId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
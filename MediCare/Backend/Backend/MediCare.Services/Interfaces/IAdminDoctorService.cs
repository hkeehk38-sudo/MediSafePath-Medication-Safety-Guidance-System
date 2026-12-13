using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.Admin;

namespace MediCare.Services.Interfaces;

public interface IAdminDoctorService
{
    Task<ServiceResult<PagedResult<AdminDoctorDto>>> GetDoctorsAsync(
        DoctorApprovalStatus? status,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminDoctorDto>> GetDoctorAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<DoctorStatusChangeResultDto>> ApproveAsync(
        Guid adminUserId,
        Guid doctorProfileId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<DoctorStatusChangeResultDto>> RejectAsync(
        Guid adminUserId,
        Guid doctorProfileId,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<DoctorStatusChangeResultDto>> SuspendAsync(
        Guid adminUserId,
        Guid doctorProfileId,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
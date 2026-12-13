using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.Admin;
using MediCare.Services.Interfaces;

namespace MediCare.Services.Services;

public sealed class AdminDoctorService : IAdminDoctorService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAdminRepository _adminRepository;

    public AdminDoctorService(
        IUnitOfWork unitOfWork,
        IAdminRepository adminRepository)
    {
        _unitOfWork = unitOfWork;
        _adminRepository = adminRepository;
    }

    public async Task<ServiceResult<PagedResult<AdminDoctorDto>>> GetDoctorsAsync(
        DoctorApprovalStatus? status,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var term = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();

        if (term is { Length: > 100 })
        {
            term = term[..100];
        }

        var (items, totalCount) = await _adminRepository.SearchDoctorsAsync(
            status,
            term,
            page,
            pageSize,
            cancellationToken);

        var dtos = items.Select(MapToDto).ToList();

        return ServiceResult<PagedResult<AdminDoctorDto>>.Success(
            new PagedResult<AdminDoctorDto>(dtos, page, pageSize, totalCount));
    }

    public async Task<ServiceResult<AdminDoctorDto>> GetDoctorAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default)
    {
        var row = await _adminRepository.GetDoctorAsync(
            doctorProfileId,
            cancellationToken);

        if (row is null)
        {
            return ServiceResult<AdminDoctorDto>.Failure(
                ServiceError.NotFound,
                "Doctor was not found.");
        }

        return ServiceResult<AdminDoctorDto>.Success(MapToDto(row));
    }

    public Task<ServiceResult<DoctorStatusChangeResultDto>> ApproveAsync(
        Guid adminUserId,
        Guid doctorProfileId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        return ChangeStatusAsync(
            adminUserId,
            doctorProfileId,
            DoctorApprovalStatus.Approved,
            null,
            ipAddress,
            cancellationToken);
    }

    public Task<ServiceResult<DoctorStatusChangeResultDto>> RejectAsync(
        Guid adminUserId,
        Guid doctorProfileId,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        return ChangeStatusAsync(
            adminUserId,
            doctorProfileId,
            DoctorApprovalStatus.Rejected,
            reason,
            ipAddress,
            cancellationToken);
    }

    public Task<ServiceResult<DoctorStatusChangeResultDto>> SuspendAsync(
        Guid adminUserId,
        Guid doctorProfileId,
        string reason,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        return ChangeStatusAsync(
            adminUserId,
            doctorProfileId,
            DoctorApprovalStatus.Suspended,
            reason,
            ipAddress,
            cancellationToken);
    }

    private async Task<ServiceResult<DoctorStatusChangeResultDto>> ChangeStatusAsync(
        Guid adminUserId,
        Guid doctorProfileId,
        DoctorApprovalStatus target,
        string? reason,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        string? cleanReason = null;

        if (target != DoctorApprovalStatus.Approved)
        {
            cleanReason = reason?.Trim();

            if (string.IsNullOrWhiteSpace(cleanReason) ||
                cleanReason.Length < 3)
            {
                return ServiceResult<DoctorStatusChangeResultDto>.Failure(
                    ServiceError.ValidationFailed,
                    "A reason of at least 3 characters is required.");
            }

            if (cleanReason.Length > 300)
            {
                cleanReason = cleanReason[..300];
            }
        }

        var doctor = await _unitOfWork.Doctors.GetByIdAsync(
            doctorProfileId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<DoctorStatusChangeResultDto>.Failure(
                ServiceError.NotFound,
                "Doctor was not found.");
        }

        if (!CanMove(doctor.ApprovalStatus, target))
        {
            return ServiceResult<DoctorStatusChangeResultDto>.Failure(
                ServiceError.Conflict,
                $"A doctor with status '{doctor.ApprovalStatus}' cannot be changed to '{target}'.");
        }

        var notificationType = target switch
        {
            DoctorApprovalStatus.Approved => "DoctorApproved",
            DoctorApprovalStatus.Rejected => "DoctorRejected",
            _ => "DoctorSuspended"
        };

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var now = DateTime.UtcNow;

            doctor.ApprovalStatus = target;
            doctor.IsListed = target == DoctorApprovalStatus.Approved;

            await _unitOfWork.AuditLogs.AddAsync(
                new AuditLog
                {
                    ActorUserId = adminUserId,
                    Action = $"Doctor.{target}",
                    EntityType = nameof(DoctorProfile),
                    EntityId = doctor.Id.ToString(),
                    PatientProfileId = null,
                    OccurredAtUtc = now,
                    IpAddress = ipAddress,
                    Details = cleanReason
                },
                token);

            await _unitOfWork.AddNotificationAsync(
                new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = doctor.UserId,
                    AppointmentId = null,
                    Channel = NotificationChannel.InApp,
                    Status = NotificationStatus.Sent,
                    Type = notificationType,
                    Payload = "{}",
                    DedupKey = $"doctor:{doctor.Id}:{target}:{Guid.NewGuid():N}",
                    ScheduledAtUtc = now,
                    SentAtUtc = now,
                    CreatedAtUtc = now
                },
                token);

            return true;
        }, cancellationToken);

        var futureCount = target == DoctorApprovalStatus.Suspended
            ? await _adminRepository.CountFutureActiveAppointmentsAsync(
                doctor.Id,
                DateTime.UtcNow,
                cancellationToken)
            : 0;

        return ServiceResult<DoctorStatusChangeResultDto>.Success(
            new DoctorStatusChangeResultDto(
                doctor.Id,
                doctor.ApprovalStatus.ToString(),
                doctor.IsListed,
                futureCount));
    }

    private static bool CanMove(
        DoctorApprovalStatus from,
        DoctorApprovalStatus to)
    {
        return to switch
        {
            DoctorApprovalStatus.Approved =>
                from is DoctorApprovalStatus.PendingApproval
                     or DoctorApprovalStatus.Rejected
                     or DoctorApprovalStatus.Suspended,
            DoctorApprovalStatus.Rejected =>
                from is DoctorApprovalStatus.PendingApproval,
            DoctorApprovalStatus.Suspended =>
                from is DoctorApprovalStatus.Approved,
            _ => false
        };
    }

    private static AdminDoctorDto MapToDto(AdminDoctorRow row)
    {
        return new AdminDoctorDto(
            row.DoctorProfileId,
            row.UserId,
            row.FullName,
            row.Email,
            row.PhoneNumber,
            row.EmailConfirmed,
            row.IsUserActive,
            row.RegisteredAtUtc,
            row.LicenseNumber,
            row.City,
            row.Bio,
            row.ConsultationFee,
            row.SlotMinutes,
            row.ApprovalStatus.ToString(),
            row.IsListed,
            row.Specializations);
    }
}
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.Common;
using MediCare.Services.DTOs;

namespace MediCare.Services.AdminManagement;

public interface IAdminAppointmentService
{
    Task<ServiceResult<PagedResult<AdminAppointmentDto>>> GetAppointmentsAsync(
        AdminAppointmentFilter filter,
        CancellationToken cancellationToken = default);
}

public sealed class AdminAppointmentService : IAdminAppointmentService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAdminManagementRepository _repository;

    public AdminAppointmentService(
        IUnitOfWork unitOfWork,
        IAdminManagementRepository repository)
    {
        _unitOfWork = unitOfWork;
        _repository = repository;
    }

    public async Task<ServiceResult<PagedResult<AdminAppointmentDto>>> GetAppointmentsAsync(
        AdminAppointmentFilter filter,
        CancellationToken cancellationToken = default)
    {
        if (filter.From.HasValue &&
            filter.To.HasValue &&
            filter.From.Value > filter.To.Value)
        {
            return ServiceResult<PagedResult<AdminAppointmentDto>>.Failure(
                ServiceError.ValidationFailed,
                "'from' must not be after 'to'.");
        }

        var page = Math.Max(filter.Page, 1);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var settings = await _unitOfWork.ClinicSettings.GetAllAsync(cancellationToken);
        var timeZone = ClinicTime.Resolve(settings);

        DateTime? fromUtc = filter.From.HasValue
            ? ClinicTime.StartOfLocalDayUtc(filter.From.Value, timeZone)
            : null;

   
        DateTime? toUtcExclusive = filter.To.HasValue
            ? ClinicTime.StartOfLocalDayUtc(filter.To.Value.AddDays(1), timeZone)
            : null;

        var (items, totalCount) = await _repository.SearchAppointmentsAsync(
            fromUtc,
            toUtcExclusive,
            filter.DoctorProfileId,
            filter.PatientProfileId,
            filter.Status,
            page,
            pageSize,
            cancellationToken);

        var dtos = items.Select(row => new AdminAppointmentDto(
            row.Id,
            row.StartUtc,
            row.EndUtc,
            row.Status.ToString(),
            row.FeeSnapshot,
            row.CreatedAtUtc,
            row.PreviousAppointmentId,
            row.DoctorProfileId,
            row.DoctorName,
            row.DoctorCity,
            row.PatientProfileId,
            row.PatientName,
            row.PatientPhone)).ToList();

        return ServiceResult<PagedResult<AdminAppointmentDto>>.Success(
            new PagedResult<AdminAppointmentDto>(dtos, page, pageSize, totalCount));
    }
}
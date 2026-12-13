using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.Common;
using MediCare.Services.DTOs;

namespace MediCare.Services.AppointmentQueries;

public sealed class AppointmentListFilter
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public AppointmentStatus? Status { get; set; }
    public AppointmentListScope Scope { get; set; } = AppointmentListScope.All;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public interface IAppointmentQueryService
{
    Task<ServiceResult<PagedResult<AppointmentSummaryDto>>> SearchForPatientAsync(
        Guid patientUserId,
        AppointmentListFilter filter,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResult<AppointmentSummaryDto>>> SearchForDoctorAsync(
        Guid doctorUserId,
        AppointmentListFilter filter,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<AppointmentSummaryDto>>> GetDoctorCalendarAsync(
        Guid doctorUserId,
        DateOnly from,
        DateOnly to,
        AppointmentStatus? status,
        CancellationToken cancellationToken = default);
}

public sealed class AppointmentQueryService : IAppointmentQueryService
{
    private const int MaximumCalendarDays = 62;
    private const int MaximumCalendarItems = 500;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IAppointmentQueryRepository _repository;

    public AppointmentQueryService(
        IUnitOfWork unitOfWork,
        IAppointmentQueryRepository repository)
    {
        _unitOfWork = unitOfWork;
        _repository = repository;
    }

    public async Task<ServiceResult<PagedResult<AppointmentSummaryDto>>> SearchForPatientAsync(
        Guid patientUserId,
        AppointmentListFilter filter,
        CancellationToken cancellationToken = default)
    {
        var patient = await _unitOfWork.Patients.GetByUserIdAsync(
            patientUserId,
            cancellationToken);

        if (patient is null)
        {
            return ServiceResult<PagedResult<AppointmentSummaryDto>>.Failure(
                ServiceError.Forbidden,
                "Patient profile was not found for the current user.");
        }

        return await SearchAsync(null, patient.Id, filter, cancellationToken);
    }

    public async Task<ServiceResult<PagedResult<AppointmentSummaryDto>>> SearchForDoctorAsync(
        Guid doctorUserId,
        AppointmentListFilter filter,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            doctorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<PagedResult<AppointmentSummaryDto>>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found for the current user.");
        }

        return await SearchAsync(doctor.Id, null, filter, cancellationToken);
    }

    public async Task<ServiceResult<IReadOnlyList<AppointmentSummaryDto>>> GetDoctorCalendarAsync(
        Guid doctorUserId,
        DateOnly from,
        DateOnly to,
        AppointmentStatus? status,
        CancellationToken cancellationToken = default)
    {
        if (from > to)
        {
            return CalendarInvalid("'from' must not be after 'to'.");
        }

        if (to.DayNumber - from.DayNumber >= MaximumCalendarDays)
        {
            return CalendarInvalid($"The range must not exceed {MaximumCalendarDays} days.");
        }

        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            doctorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<IReadOnlyList<AppointmentSummaryDto>>.Failure(
                ServiceError.Forbidden,
                "Doctor profile was not found for the current user.");
        }

        var settings = await _unitOfWork.ClinicSettings.GetAllAsync(cancellationToken);
        var timeZone = ClinicTime.Resolve(settings);

        var fromUtc = ClinicTime.StartOfLocalDayUtc(from, timeZone);
        var toUtcExclusive = ClinicTime.StartOfLocalDayUtc(to.AddDays(1), timeZone);

        var rows = await _repository.GetDoctorRangeAsync(
            doctor.Id,
            fromUtc,
            toUtcExclusive,
            status,
            MaximumCalendarItems,
            cancellationToken);

        return ServiceResult<IReadOnlyList<AppointmentSummaryDto>>.Success(
            rows.Select(MapToDto).ToList());
    }

    private async Task<ServiceResult<PagedResult<AppointmentSummaryDto>>> SearchAsync(
        Guid? doctorProfileId,
        Guid? patientProfileId,
        AppointmentListFilter filter,
        CancellationToken cancellationToken)
    {
        if (filter.From.HasValue &&
            filter.To.HasValue &&
            filter.From.Value > filter.To.Value)
        {
            return ServiceResult<PagedResult<AppointmentSummaryDto>>.Failure(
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

        var (items, totalCount) = await _repository.SearchAsync(
            doctorProfileId,
            patientProfileId,
            fromUtc,
            toUtcExclusive,
            filter.Status,
            filter.Scope,
            DateTime.UtcNow,
            page,
            pageSize,
            cancellationToken);

        var dtos = items.Select(MapToDto).ToList();

        return ServiceResult<PagedResult<AppointmentSummaryDto>>.Success(
            new PagedResult<AppointmentSummaryDto>(dtos, page, pageSize, totalCount));
    }

    private static AppointmentSummaryDto MapToDto(AppointmentListRow row)
    {
        return new AppointmentSummaryDto(
            row.Id,
            row.DoctorProfileId,
            row.PatientProfileId,
            row.DoctorName,
            row.PatientName,
            row.StartUtc,
            row.EndUtc,
            row.Status,
            row.FeeSnapshot,
            row.Reason,
            row.DecisionReason);
    }

    private static ServiceResult<IReadOnlyList<AppointmentSummaryDto>> CalendarInvalid(
        string message)
    {
        return ServiceResult<IReadOnlyList<AppointmentSummaryDto>>.Failure(
            ServiceError.ValidationFailed,
            message);
    }
}
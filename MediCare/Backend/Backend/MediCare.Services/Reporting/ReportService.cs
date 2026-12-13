using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.Common;
using MediCare.Services.DTOs;

namespace MediCare.Services.Reporting;

public interface IReportService
{
    Task<ServiceResult<AdminOverviewDto>> GetOverviewAsync(
        DateOnly? from, DateOnly? to,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<MonthlyAppointmentsDto>> GetMonthlyAppointmentsAsync(
        int? year,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<MonthlyRevenueDto>> GetMonthlyRevenueAsync(
        int? year,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<TopDoctorDto>>> GetTopDoctorsAsync(
        DateOnly? from, DateOnly? to, int take,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<TopSpecializationDto>>> GetTopSpecializationsAsync(
        DateOnly? from, DateOnly? to, int take,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PatientTrendsDto>> GetPatientTrendsAsync(
        CancellationToken cancellationToken = default);
}

public sealed class ReportService : IReportService
{
    private const string RevenueNote =
        "Expected consultation revenue (sum of fees captured at booking for Completed appointments). Not collected payments.";

    private readonly IReportRepository _reports;
    private readonly IClinicSettingsRepository _settings;

    public ReportService(
        IReportRepository reports,
        IClinicSettingsRepository settings)
    {
        _reports = reports;
        _settings = settings;
    }


    public async Task<ServiceResult<AdminOverviewDto>> GetOverviewAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default)
    {
        var rangeError = ValidateRange(from, to);

        if (rangeError is not null)
        {
            return ServiceResult<AdminOverviewDto>.Failure(
                ServiceError.ValidationFailed,
                rangeError);
        }

        var timeZone = await GetTimeZoneAsync(cancellationToken);
        var (fromUtc, toUtc) = ToUtcRange(from, to, timeZone);

        var counts = await _reports.GetStatusCountsAsync(fromUtc, toUtc, cancellationToken);
        var people = await _reports.GetPeopleCountsAsync(cancellationToken);
        var revenue = await _reports.GetExpectedRevenueAsync(fromUtc, toUtc, cancellationToken);

        var byStatus = Enum.GetValues<AppointmentStatus>()
            .Select(status => new StatusCountDto(
                status.ToString(),
                counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0))
            .ToList();

        return ServiceResult<AdminOverviewDto>.Success(
            new AdminOverviewDto(
                people.TotalPatients,
                people.ActivePatients,
                people.ApprovedDoctors,
                people.PendingDoctors,
                byStatus.Sum(s => s.Count),
                byStatus,
                revenue,
                RevenueNote));
    }


    public async Task<ServiceResult<MonthlyAppointmentsDto>> GetMonthlyAppointmentsAsync(
        int? year,
        CancellationToken cancellationToken = default)
    {
        var timeZone = await GetTimeZoneAsync(cancellationToken);
        var resolvedYear = ResolveYear(year, timeZone);

        if (!IsValidYear(resolvedYear))
        {
            return ServiceResult<MonthlyAppointmentsDto>.Failure(
                ServiceError.ValidationFailed,
                "Year must be between 2000 and 2100.");
        }

        var rows = await LoadYearRowsAsync(resolvedYear, timeZone, cancellationToken);

        var months = Enumerable.Range(1, 12).Select(month =>
        {
            var inMonth = rows.Where(r => r.Local.Month == month).ToList();

            return new MonthlyAppointmentsItemDto(
                month,
                inMonth.Count,
                inMonth.Count(r => r.Status == AppointmentStatus.Pending),
                inMonth.Count(r => r.Status == AppointmentStatus.Confirmed),
                inMonth.Count(r => r.Status == AppointmentStatus.Rejected),
                inMonth.Count(r => r.Status == AppointmentStatus.Cancelled),
                inMonth.Count(r => r.Status == AppointmentStatus.Rescheduled),
                inMonth.Count(r => r.Status == AppointmentStatus.Completed),
                inMonth.Count(r => r.Status == AppointmentStatus.NoShow));
        }).ToList();

        return ServiceResult<MonthlyAppointmentsDto>.Success(
            new MonthlyAppointmentsDto(resolvedYear, timeZone.Id, months));
    }

    public async Task<ServiceResult<MonthlyRevenueDto>> GetMonthlyRevenueAsync(
        int? year,
        CancellationToken cancellationToken = default)
    {
        var timeZone = await GetTimeZoneAsync(cancellationToken);
        var resolvedYear = ResolveYear(year, timeZone);

        if (!IsValidYear(resolvedYear))
        {
            return ServiceResult<MonthlyRevenueDto>.Failure(
                ServiceError.ValidationFailed,
                "Year must be between 2000 and 2100.");
        }

        var rows = await LoadYearRowsAsync(resolvedYear, timeZone, cancellationToken);

        var months = Enumerable.Range(1, 12).Select(month =>
        {
            var completed = rows
                .Where(r => r.Local.Month == month &&
                            r.Status == AppointmentStatus.Completed)
                .ToList();

            return new MonthlyRevenueItemDto(
                month,
                completed.Count,
                completed.Sum(r => r.FeeSnapshot));
        }).ToList();

        return ServiceResult<MonthlyRevenueDto>.Success(
            new MonthlyRevenueDto(
                resolvedYear,
                RevenueNote,
                months.Sum(m => m.ExpectedRevenue),
                months));
    }


    public async Task<ServiceResult<IReadOnlyList<TopDoctorDto>>> GetTopDoctorsAsync(
        DateOnly? from,
        DateOnly? to,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rangeError = ValidateRange(from, to);

        if (rangeError is not null)
        {
            return ServiceResult<IReadOnlyList<TopDoctorDto>>.Failure(
                ServiceError.ValidationFailed,
                rangeError);
        }

        var timeZone = await GetTimeZoneAsync(cancellationToken);
        var (fromUtc, toUtc) = ToUtcRange(from, to, timeZone);

        var rows = await _reports.GetTopDoctorsAsync(
            fromUtc,
            toUtc,
            Math.Clamp(take, 1, 20),
            cancellationToken);

        return ServiceResult<IReadOnlyList<TopDoctorDto>>.Success(
            rows.Select(r => new TopDoctorDto(
                r.DoctorProfileId,
                r.DoctorName,
                r.City,
                r.CompletedCount,
                r.ExpectedRevenue)).ToList());
    }


    public async Task<ServiceResult<IReadOnlyList<TopSpecializationDto>>> GetTopSpecializationsAsync(
        DateOnly? from,
        DateOnly? to,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rangeError = ValidateRange(from, to);

        if (rangeError is not null)
        {
            return ServiceResult<IReadOnlyList<TopSpecializationDto>>.Failure(
                ServiceError.ValidationFailed,
                rangeError);
        }

        var timeZone = await GetTimeZoneAsync(cancellationToken);
        var (fromUtc, toUtc) = ToUtcRange(from, to, timeZone);

        var rows = await _reports.GetTopSpecializationsAsync(
            fromUtc,
            toUtc,
            Math.Clamp(take, 1, 20),
            cancellationToken);

        return ServiceResult<IReadOnlyList<TopSpecializationDto>>.Success(
            rows.Select(r => new TopSpecializationDto(
                r.SpecializationId,
                r.Name,
                r.CompletedCount)).ToList());
    }

    public async Task<ServiceResult<PatientTrendsDto>> GetPatientTrendsAsync(
        CancellationToken cancellationToken = default)
    {
        var timeZone = await GetTimeZoneAsync(cancellationToken);
        var rows = await _reports.GetPatientDemographicsAsync(cancellationToken);

        var today = DateOnly.FromDateTime(
            ClinicTime.ToLocal(DateTime.UtcNow, timeZone));

        var bands = new[] { "0-17", "18-29", "30-44", "45-59", "60+" };
        var counts = new int[bands.Length];
        var withoutBirthDate = 0;

        foreach (var row in rows)
        {
            if (row.DateOfBirth is null)
            {
                withoutBirthDate++;
                continue;
            }

            var age = CalculateAge(row.DateOfBirth.Value, today);

            var index = age switch
            {
                < 18 => 0,
                < 30 => 1,
                < 45 => 2,
                < 60 => 3,
                _ => 4
            };

            counts[index]++;
        }

        var ageBands = bands
            .Select((band, i) => new AgeBandDto(band, counts[i]))
            .ToList();

        var localRegistrations = rows
            .Select(r => ClinicTime.ToLocal(r.RegisteredAtUtc, timeZone))
            .ToList();

        var currentMonthStart = new DateTime(today.Year, today.Month, 1);

        var registrations = Enumerable.Range(0, 12)
            .Select(offset => currentMonthStart.AddMonths(-(11 - offset)))
            .Select(monthStart => new MonthlyRegistrationDto(
                monthStart.Year,
                monthStart.Month,
                localRegistrations.Count(l =>
                    l.Year == monthStart.Year && l.Month == monthStart.Month)))
            .ToList();

        return ServiceResult<PatientTrendsDto>.Success(
            new PatientTrendsDto(ageBands, withoutBirthDate, registrations));
    }

    private sealed record LocalRow(DateTime Local, AppointmentStatus Status, decimal FeeSnapshot);

    private async Task<List<LocalRow>> LoadYearRowsAsync(
        int year,
        TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
   
        var fromUtc = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(-1);
        var toUtc = new DateTime(year + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(1);

        var rows = await _reports.GetAppointmentTimesAsync(fromUtc, toUtc, cancellationToken);

        return rows
            .Select(r => new LocalRow(
                ClinicTime.ToLocal(r.StartUtc, timeZone),
                r.Status,
                r.FeeSnapshot))
            .Where(r => r.Local.Year == year)
            .ToList();
    }

    private async Task<TimeZoneInfo> GetTimeZoneAsync(CancellationToken cancellationToken)
    {
        var settings = await _settings.GetAllAsync(cancellationToken);
        return ClinicTime.Resolve(settings);
    }

    private static (DateTime? FromUtc, DateTime? ToUtcExclusive) ToUtcRange(
        DateOnly? from,
        DateOnly? to,
        TimeZoneInfo timeZone)
    {
        DateTime? fromUtc = from.HasValue
            ? ClinicTime.StartOfLocalDayUtc(from.Value, timeZone)
            : null;

        DateTime? toUtc = to.HasValue
            ? ClinicTime.StartOfLocalDayUtc(to.Value.AddDays(1), timeZone)
            : null;

        return (fromUtc, toUtc);
    }

    private static string? ValidateRange(DateOnly? from, DateOnly? to)
    {
        return from.HasValue && to.HasValue && from.Value > to.Value
            ? "'from' must not be after 'to'."
            : null;
    }

    private static int ResolveYear(int? year, TimeZoneInfo timeZone)
    {
        return year ?? ClinicTime.ToLocal(DateTime.UtcNow, timeZone).Year;
    }

    private static bool IsValidYear(int year) => year is >= 2000 and <= 2100;

    private static int CalculateAge(DateOnly birthDate, DateOnly today)
    {
        var age = today.Year - birthDate.Year;

        if (birthDate.AddYears(age) > today)
        {
            age--;
        }

        return age;
    }
}
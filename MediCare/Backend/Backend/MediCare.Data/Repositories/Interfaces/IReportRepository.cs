using MediCare.Data.Enums;

namespace MediCare.Data.Repositories.Interfaces;

public sealed record StatusCountRow(AppointmentStatus Status, int Count);

public sealed record AppointmentTimeRow(
    DateTime StartUtc,
    AppointmentStatus Status,
    decimal FeeSnapshot);

public sealed record TopDoctorRow(
    Guid DoctorProfileId,
    string DoctorName,
    string City,
    int CompletedCount,
    decimal ExpectedRevenue);

public sealed record TopSpecializationRow(
    Guid SpecializationId,
    string Name,
    int CompletedCount);

public sealed record PatientDemographicRow(
    DateOnly? DateOfBirth,
    DateTime RegisteredAtUtc);

public sealed record PeopleCountsRow(
    int TotalPatients,
    int ActivePatients,
    int ApprovedDoctors,
    int PendingDoctors);

public interface IReportRepository
{
    Task<IReadOnlyList<StatusCountRow>> GetStatusCountsAsync(
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        CancellationToken cancellationToken = default);

    Task<decimal> GetExpectedRevenueAsync(
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        CancellationToken cancellationToken = default);

    Task<PeopleCountsRow> GetPeopleCountsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AppointmentTimeRow>> GetAppointmentTimesAsync(
        DateTime fromUtc,
        DateTime toUtcExclusive,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TopDoctorRow>> GetTopDoctorsAsync(
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TopSpecializationRow>> GetTopSpecializationsAsync(
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PatientDemographicRow>> GetPatientDemographicsAsync(
        CancellationToken cancellationToken = default);
}
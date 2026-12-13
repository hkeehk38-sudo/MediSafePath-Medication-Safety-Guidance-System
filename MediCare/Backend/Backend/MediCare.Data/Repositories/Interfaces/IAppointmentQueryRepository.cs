using MediCare.Data.Enums;

namespace MediCare.Data.Repositories.Interfaces;

public sealed class AppointmentListRow
{
    public Guid Id { get; init; }
    public Guid DoctorProfileId { get; init; }
    public Guid PatientProfileId { get; init; }
    public string DoctorName { get; init; } = string.Empty;
    public string PatientName { get; init; } = string.Empty;
    public DateTime StartUtc { get; init; }
    public DateTime EndUtc { get; init; }
    public AppointmentStatus Status { get; init; }
    public decimal FeeSnapshot { get; init; }
    public string? Reason { get; init; }
    public string? DecisionReason { get; init; }
}

public interface IAppointmentQueryRepository
{
    Task<(IReadOnlyList<AppointmentListRow> Items, int TotalCount)> SearchAsync(
        Guid? doctorProfileId,
        Guid? patientProfileId,
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        AppointmentStatus? status,
        AppointmentListScope scope,
        DateTime nowUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AppointmentListRow>> GetDoctorRangeAsync(
        Guid doctorProfileId,
        DateTime fromUtc,
        DateTime toUtcExclusive,
        AppointmentStatus? status,
        int maxItems,
        CancellationToken cancellationToken = default);
}
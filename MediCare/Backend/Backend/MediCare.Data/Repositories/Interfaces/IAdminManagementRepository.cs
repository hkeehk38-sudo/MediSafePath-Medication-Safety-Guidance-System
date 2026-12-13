using MediCare.Data.Entities;
using MediCare.Data.Enums;

namespace MediCare.Data.Repositories.Interfaces;

public sealed class AdminPatientRow
{
    public Guid PatientProfileId { get; init; }
    public Guid UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
    public bool EmailConfirmed { get; init; }
    public bool IsActive { get; init; }
    public DateTime RegisteredAtUtc { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public int TotalAppointments { get; init; }
    public int UpcomingActiveAppointments { get; init; }
}

public sealed class AdminSpecializationRow
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public int DoctorsCount { get; init; }
}

public sealed class AdminAppointmentRow
{
    public Guid Id { get; init; }
    public DateTime StartUtc { get; init; }
    public DateTime EndUtc { get; init; }
    public AppointmentStatus Status { get; init; }
    public decimal FeeSnapshot { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public Guid? PreviousAppointmentId { get; init; }
    public Guid DoctorProfileId { get; init; }
    public string DoctorName { get; init; } = string.Empty;
    public string DoctorCity { get; init; } = string.Empty;
    public Guid PatientProfileId { get; init; }
    public string PatientName { get; init; } = string.Empty;
    public string? PatientPhone { get; init; }
}

public interface IAdminManagementRepository
{
    // ----- المرضى -----
    Task<(IReadOnlyList<AdminPatientRow> Items, int TotalCount)> SearchPatientsAsync(
        bool? isActive,
        string? keyword,
        int page,
        int pageSize,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);

    Task<AdminPatientRow?> GetPatientAsync(
        Guid patientProfileId,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);

    // نسخة "متتبَّعة" (للتعديل) ومعاها اليوزر
    Task<PatientProfile?> GetPatientForUpdateAsync(
        Guid patientProfileId,
        CancellationToken cancellationToken = default);

    // ----- التخصصات -----
    Task<IReadOnlyList<AdminSpecializationRow>> GetSpecializationsAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<AdminSpecializationRow?> GetSpecializationRowAsync(
        Guid specializationId,
        CancellationToken cancellationToken = default);

    Task<Specialization?> GetSpecializationForUpdateAsync(
        Guid specializationId,
        CancellationToken cancellationToken = default);

    Task<bool> SpecializationNameExistsAsync(
        string name,
        Guid? excludeId,
        CancellationToken cancellationToken = default);

    Task<int> CountDoctorsUsingSpecializationAsync(
        Guid specializationId,
        CancellationToken cancellationToken = default);

    Task AddSpecializationAsync(
        Specialization specialization,
        CancellationToken cancellationToken = default);

    void RemoveSpecialization(Specialization specialization);


    Task<IReadOnlyList<ClinicSetting>> GetSettingsForUpdateAsync(
        CancellationToken cancellationToken = default);

    Task AddSettingAsync(
        ClinicSetting setting,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<AdminAppointmentRow> Items, int TotalCount)> SearchAppointmentsAsync(
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        Guid? doctorProfileId,
        Guid? patientProfileId,
        AppointmentStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
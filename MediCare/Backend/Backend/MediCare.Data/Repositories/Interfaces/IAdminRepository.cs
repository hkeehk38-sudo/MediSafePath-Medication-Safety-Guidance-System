using MediCare.Data.Enums;

namespace MediCare.Data.Repositories.Interfaces;

public sealed class AdminDoctorRow
{
    public Guid DoctorProfileId { get; init; }
    public Guid UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
    public bool EmailConfirmed { get; init; }
    public bool IsUserActive { get; init; }
    public DateTime RegisteredAtUtc { get; init; }
    public string LicenseNumber { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string Bio { get; init; } = string.Empty;
    public decimal ConsultationFee { get; init; }
    public short SlotMinutes { get; init; }
    public DoctorApprovalStatus ApprovalStatus { get; init; }
    public bool IsListed { get; init; }
    public List<string> Specializations { get; init; } = new();
}

public interface IAdminRepository
{
    Task<(IReadOnlyList<AdminDoctorRow> Items, int TotalCount)> SearchDoctorsAsync(
        DoctorApprovalStatus? status,
        string? keyword,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AdminDoctorRow?> GetDoctorAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default);

    Task<int> CountFutureActiveAppointmentsAsync(
        Guid doctorProfileId,
        DateTime fromUtc,
        CancellationToken cancellationToken = default);
}
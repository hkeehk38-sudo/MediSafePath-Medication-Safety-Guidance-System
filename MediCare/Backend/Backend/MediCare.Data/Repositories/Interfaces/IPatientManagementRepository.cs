using MediCare.Data.Entities;

namespace MediCare.Data.Repositories.Interfaces;

public sealed class PatientSummaryRow
{
    public Guid PatientProfileId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public DateOnly? DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public string? MedicalHistorySummary { get; init; }
}

public interface IPatientManagementRepository
{
    Task<PatientProfile?> GetProfileForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PatientAllergy>> GetAllergiesAsync(
        Guid patientProfileId,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<PatientAllergy?> GetAllergyForUpdateAsync(
        Guid patientProfileId,
        Guid allergyId,
        CancellationToken cancellationToken = default);

    Task<bool> ActiveAllergyExistsAsync(
        Guid patientProfileId,
        string allergen,
        Guid? excludeAllergyId,
        CancellationToken cancellationToken = default);

    Task AddAllergyAsync(
        PatientAllergy allergy,
        CancellationToken cancellationToken = default);

    Task<PatientSummaryRow?> GetSummaryRowAsync(
        Guid patientProfileId,
        CancellationToken cancellationToken = default);
}
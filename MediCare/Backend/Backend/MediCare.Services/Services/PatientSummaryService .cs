using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using MediCare.Services.Interfaces;


namespace MediCare.Services.Services
{
    public sealed class PatientSummaryService : IPatientSummaryService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPatientManagementRepository _repository;
        private readonly IAuditLogService _auditLogService;

        public PatientSummaryService(
            IUnitOfWork unitOfWork,
            IPatientManagementRepository repository,
            IAuditLogService auditLogService)
        {
            _unitOfWork = unitOfWork;
            _repository = repository;
            _auditLogService = auditLogService;
        }

        public async Task<ServiceResult<DoctorPatientSummaryDto>> GetForDoctorAsync(
            Guid doctorUserId,
            Guid patientProfileId,
            string? ipAddress,
            CancellationToken cancellationToken = default)
        {
            var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
                doctorUserId,
                cancellationToken);

            if (doctor is null)
            {
                return Forbidden();
            }

            var related = await _unitOfWork.MedicalRecords.HasDoctorPatientRelationshipAsync(
                doctor.Id,
                patientProfileId,
                cancellationToken);

            if (!related)
            {
                await _auditLogService.LogAsync(
                    doctorUserId,
                    "PatientSummary.AccessDenied",
                    nameof(PatientProfile),
                    patientProfileId.ToString(),
                    patientProfileId,
                    ipAddress,
                    null,
                    cancellationToken);

                return Forbidden();
            }

            var row = await _repository.GetSummaryRowAsync(
                patientProfileId,
                cancellationToken);

            if (row is null)
            {
                return Forbidden();
            }

            var allergies = await _repository.GetAllergiesAsync(
                patientProfileId,
                false,
                cancellationToken);

            await _auditLogService.LogAsync(
                doctorUserId,
                "PatientSummary.Viewed",
                nameof(PatientProfile),
                patientProfileId.ToString(),
                patientProfileId,
                ipAddress,
                null,
                cancellationToken);

            var summary = new DoctorPatientSummaryDto(
                row.PatientProfileId,
                row.FullName,
                CalculateAge(row.DateOfBirth),
                row.Gender,
                row.MedicalHistorySummary,
                allergies
                    .Select(a => new DoctorAllergyBriefDto(
                        a.Allergen,
                        a.Reaction,
                        a.ConfirmedAtUtc.HasValue))
                    .ToList());

            return ServiceResult<DoctorPatientSummaryDto>.Success(summary);
        }

        private static int? CalculateAge(DateOnly? dateOfBirth)
        {
            if (dateOfBirth is null)
            {
                return null;
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var age = today.Year - dateOfBirth.Value.Year;

            if (dateOfBirth.Value.AddYears(age) > today)
            {
                age--;
            }

            return age;
        }

        private static ServiceResult<DoctorPatientSummaryDto> Forbidden() =>
            ServiceResult<DoctorPatientSummaryDto>.Failure(
                ServiceError.Forbidden,
                "You are not authorized to view this patient's summary.");
    }
}

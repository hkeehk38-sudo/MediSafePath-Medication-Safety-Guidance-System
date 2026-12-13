using MediCare.Services.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MediCare.Services.Interfaces
{
    public interface IPatientProfileService
    {
        Task<ServiceResult<PatientProfileDto>> GetMyProfileAsync(
            Guid userId,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<PatientProfileDto>> UpdateMyProfileAsync(
            Guid userId,
            UpdatePatientProfileRequest request,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<IReadOnlyList<PatientAllergyDto>>> GetMyAllergiesAsync(
            Guid userId,
            bool includeInactive,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<PatientAllergyDto>> AddAllergyAsync(
            Guid userId,
            SaveAllergyRequest request,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<PatientAllergyDto>> UpdateAllergyAsync(
            Guid userId,
            Guid allergyId,
            UpdateAllergyRequest request,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task<ServiceResult<bool>> RemoveAllergyAsync(
            Guid userId,
            Guid allergyId,
            string? ipAddress,
            CancellationToken cancellationToken = default);
    }
}

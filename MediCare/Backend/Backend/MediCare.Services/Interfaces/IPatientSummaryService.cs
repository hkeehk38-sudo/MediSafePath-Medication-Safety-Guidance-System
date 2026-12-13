using MediCare.Services.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MediCare.Services.Interfaces
{
    public interface IPatientSummaryService
    {
        Task<ServiceResult<DoctorPatientSummaryDto>> GetForDoctorAsync(
            Guid doctorUserId,
            Guid patientProfileId,
            string? ipAddress,
            CancellationToken cancellationToken = default);
    }
}

using System.Linq.Expressions;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class AdminRepository : IAdminRepository
{
    private readonly MediCareDbContext _dbContext;

    public AdminRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private static readonly Expression<Func<DoctorProfile, AdminDoctorRow>> ToRow =
        d => new AdminDoctorRow
        {
            DoctorProfileId = d.Id,
            UserId = d.UserId,
            FullName = d.User.FullName,
            Email = d.User.Email,
            PhoneNumber = d.User.PhoneNumber,
            EmailConfirmed = d.User.EmailConfirmed,
            IsUserActive = d.User.IsActive,
            RegisteredAtUtc = d.User.CreatedAtUtc,
            LicenseNumber = d.LicenseNumber,
            City = d.City,
            Bio = d.Bio,
            ConsultationFee = d.ConsultationFee,
            SlotMinutes = d.SlotMinutes,
            ApprovalStatus = d.ApprovalStatus,
            IsListed = d.IsListed,
            Specializations = d.Specializations
                .Select(link => link.Specialization.Name)
                .OrderBy(name => name)
                .ToList()
        };

    public async Task<(IReadOnlyList<AdminDoctorRow> Items, int TotalCount)>
        SearchDoctorsAsync(
            DoctorApprovalStatus? status,
            string? keyword,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var query = _dbContext.DoctorProfiles.AsNoTracking().AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(d => d.ApprovalStatus == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim();

            query = query.Where(d =>
                d.User.FullName.Contains(term) ||
                (d.User.Email ?? "").Contains(term) ||
                d.LicenseNumber.Contains(term) ||
                d.City.Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(d => d.ApprovalStatus == DoctorApprovalStatus.PendingApproval ? 0 : 1)
            .ThenByDescending(d => d.User.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ToRow)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<AdminDoctorRow?> GetDoctorAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.DoctorProfiles
            .AsNoTracking()
            .Where(d => d.Id == doctorProfileId)
            .Select(ToRow)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int> CountFutureActiveAppointmentsAsync(
        Guid doctorProfileId,
        DateTime fromUtc,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Appointments.CountAsync(
            a => a.DoctorProfileId == doctorProfileId &&
                 (a.Status == AppointmentStatus.Pending ||
                  a.Status == AppointmentStatus.Confirmed) &&
                 a.StartUtc > fromUtc,
            cancellationToken);
    }
}
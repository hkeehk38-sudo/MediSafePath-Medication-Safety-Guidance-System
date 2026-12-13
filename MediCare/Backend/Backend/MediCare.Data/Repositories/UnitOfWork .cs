using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Constants;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;


namespace MediCare.Data.Repositories
{
    public sealed class UnitOfWork : IUnitOfWork
    {
        private readonly MediCareDbContext _dbContext;

        public UnitOfWork(
            MediCareDbContext dbContext,
            IAppointmentRepository appointments,
            IDoctorRepository doctors,
            IPatientRepository patients,
            IClinicSettingsRepository clinicSettings,
            IMedicalRecordRepository medicalRecords,
            IPrescriptionRepository prescriptions,
            IMedicalDocumentRepository medicalDocuments,
            IDoctorCertificateRepository doctorCertificates,
            IAuditLogRepository auditLogs)
        {
            _dbContext = dbContext;
            Appointments = appointments;
            Doctors = doctors;
            Patients = patients;
            ClinicSettings = clinicSettings;
            MedicalRecords = medicalRecords;
            Prescriptions = prescriptions;
            MedicalDocuments = medicalDocuments;
            DoctorCertificates = doctorCertificates;
            AuditLogs = auditLogs;
        }

        public IAppointmentRepository Appointments { get; }
        public IDoctorRepository Doctors { get; }
        public IPatientRepository Patients { get; }
        public IClinicSettingsRepository ClinicSettings { get; }

        public IMedicalRecordRepository MedicalRecords { get; }
        public IPrescriptionRepository Prescriptions { get; }
        public IMedicalDocumentRepository MedicalDocuments { get; }
        public IDoctorCertificateRepository DoctorCertificates { get; }
        public IAuditLogRepository AuditLogs { get; }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            return _dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken = default)
        {
            var strategy = _dbContext.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction =
                    await _dbContext.Database.BeginTransactionAsync(
                        cancellationToken);

                var result = await operation(cancellationToken);

                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return result;
            });
        }

        public async Task AcquireDoctorLockAsync(
            Guid doctorProfileId,
            CancellationToken cancellationToken = default)
        {
            var resource = $"appointment-doctor:{doctorProfileId}";

            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""
                   DECLARE @result int;
                   EXEC @result = sys.sp_getapplock
                       @Resource = {resource},
                       @LockMode = 'Exclusive',
                       @LockOwner = 'Transaction',
                       @LockTimeout = 10000;
                   IF @result < 0
                       THROW 51000, 'Could not acquire doctor booking lock.', 1;
                   """,
                cancellationToken);
        }

        public async Task AddNotificationAsync(
            Notification notification,
            CancellationToken cancellationToken = default)
        {
            if (notification.Channel != NotificationChannel.InApp)
            {
                await _dbContext.Notifications.AddAsync(
                    notification,
                    cancellationToken);

                return;
            }

            var isAccountNotice = notification.Type.StartsWith(
                "Doctor",
                StringComparison.Ordinal);

            var inAppEnabled = true;

            if (!isAccountNotice)
            {
                var preference = await _dbContext.NotificationPreferences
                    .Where(p => p.UserId == notification.UserId)
                    .Select(p => (bool?)p.InAppEnabled)
                    .FirstOrDefaultAsync(cancellationToken);

                inAppEnabled = preference != false;
            }

            if (inAppEnabled)
            {
                await _dbContext.Notifications.AddAsync(
                    notification,
                    cancellationToken);
            }

            if (NotificationTypes.EmailTypes.Contains(notification.Type))
            {
                await _dbContext.Notifications.AddAsync(
                    new Notification
                    {
                        Id = Guid.NewGuid(),
                        UserId = notification.UserId,
                        AppointmentId = notification.AppointmentId,
                        Channel = NotificationChannel.Email,
                        Status = NotificationStatus.Pending,
                        Type = notification.Type,
                        Payload = "{}",
                        DedupKey = $"email:{notification.DedupKey}",
                        ScheduledAtUtc = notification.ScheduledAtUtc,
                        CreatedAtUtc = notification.CreatedAtUtc
                    },
                    cancellationToken);
            }
        }
    }
}
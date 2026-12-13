using System.Security.Cryptography;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.Auth;
using MediCare.Services.DTOs.Doctors;
using MediCare.Services.Interfaces;

namespace MediCare.Services.Services;

public sealed class DoctorCertificateService : IDoctorCertificateService
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024;

    private static readonly HashSet<string> AllowedContentTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "application/pdf",
            "image/jpeg",
            "image/png"
        };

    private static readonly Dictionary<string, string> ExtensionMap =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["application/pdf"] = ".pdf",
            ["image/jpeg"] = ".jpg",
            ["image/png"] = ".png"
        };

    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuthService _authService;
    private readonly IAuditLogService _auditLogService;
    private readonly string _storageRoot;

    public DoctorCertificateService(
        IUnitOfWork unitOfWork,
        IAuthService authService,
        IAuditLogService auditLogService)
    {
        _unitOfWork = unitOfWork;
        _authService = authService;
        _auditLogService = auditLogService;
        _storageRoot = Path.Combine(
            Directory.GetCurrentDirectory(),
            "App_Data",
            "DoctorCertificates");
    }

    public async Task<ServiceResult<RegistrationResponse>> RegisterDoctorWithCertificatesAsync(
        RegisterDoctorRequest registrationRequest,
        CertificateFileInput graduationCertificate,
        CertificateFileInput professionalCertificate,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var gradError = await ValidateFileInputAsync(graduationCertificate, cancellationToken);
        if (gradError is not null)
        {
            return ServiceResult<RegistrationResponse>.Failure(
                ServiceError.ValidationFailed,
                $"Graduation certificate: {gradError}");
        }

        var profError = await ValidateFileInputAsync(professionalCertificate, cancellationToken);
        if (profError is not null)
        {
            return ServiceResult<RegistrationResponse>.Failure(
                ServiceError.ValidationFailed,
                $"Professional certificate: {profError}");
        }

        var regResult = await _authService.RegisterDoctorAsync(
            registrationRequest,
            cancellationToken);

        if (!regResult.Succeeded)
        {
            return regResult;
        }

        var userId = regResult.Data!.UserId;
        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(userId, cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<RegistrationResponse>.Failure(
                ServiceError.NotFound,
                "Doctor profile was not found after registration.");
        }

        var writtenPaths = new List<string>();

        try
        {
            var gradSaved = await SavePhysicalFileAsync(
                doctor.Id,
                graduationCertificate.FileStream,
                graduationCertificate.ContentType,
                cancellationToken);
            writtenPaths.Add(gradSaved.PhysicalPath);

            var profSaved = await SavePhysicalFileAsync(
                doctor.Id,
                professionalCertificate.FileStream,
                professionalCertificate.ContentType,
                cancellationToken);
            writtenPaths.Add(profSaved.PhysicalPath);

            await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;

                var cert1 = new DoctorCertificate
                {
                    Id = gradSaved.CertificateId,
                    DoctorProfileId = doctor.Id,
                    CertificateType = DoctorCertificateType.GraduationCertificate,
                    ReviewStatus = CertificateReviewStatus.Pending,
                    StorageKey = gradSaved.StorageKey,
                    OriginalFileName = SanitizeOriginalFileName(graduationCertificate.OriginalFileName),
                    ContentType = graduationCertificate.ContentType.Trim(),
                    SizeBytes = gradSaved.SizeBytes,
                    Sha256 = gradSaved.Sha256,
                    UploadedAtUtc = now,
                    IsDeleted = false
                };

                var cert2 = new DoctorCertificate
                {
                    Id = profSaved.CertificateId,
                    DoctorProfileId = doctor.Id,
                    CertificateType = DoctorCertificateType.ProfessionalBoardCertificate,
                    ReviewStatus = CertificateReviewStatus.Pending,
                    StorageKey = profSaved.StorageKey,
                    OriginalFileName = SanitizeOriginalFileName(professionalCertificate.OriginalFileName),
                    ContentType = professionalCertificate.ContentType.Trim(),
                    SizeBytes = profSaved.SizeBytes,
                    Sha256 = profSaved.Sha256,
                    UploadedAtUtc = now,
                    IsDeleted = false
                };

                await _unitOfWork.DoctorCertificates.AddAsync(cert1, ct);
                await _unitOfWork.DoctorCertificates.AddAsync(cert2, ct);

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = userId,
                        Action = "DoctorCertificate.InitialBundleUploaded",
                        EntityType = nameof(DoctorProfile),
                        EntityId = doctor.Id.ToString(),
                        PatientProfileId = null,
                        OccurredAtUtc = now,
                        IpAddress = ipAddress,
                        Details = "Uploaded graduation and professional board certificates during registration."
                    },
                    ct);

                return true;
            }, cancellationToken);

            return regResult;
        }
        catch
        {
            foreach (var path in writtenPaths)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }

            throw;
        }
    }

    public async Task<ServiceResult<DoctorCertificateDto>> UploadAsync(
        Guid doctorUserId,
        DoctorCertificateType certificateType,
        Stream fileStream,
        string originalFileName,
        string contentType,
        long sizeBytes,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(certificateType))
        {
            return ServiceResult<DoctorCertificateDto>.Failure(
                ServiceError.ValidationFailed,
                "Invalid certificate type.");
        }

        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            doctorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<DoctorCertificateDto>.Failure(
                ServiceError.NotFound,
                "Doctor profile was not found.");
        }

        if (doctor.ApprovalStatus == DoctorApprovalStatus.Suspended)
        {
            return ServiceResult<DoctorCertificateDto>.Failure(
                ServiceError.Forbidden,
                "Suspended accounts cannot upload certificates.");
        }

        var fileError = await ValidateFileInputAsync(
            new CertificateFileInput(
                certificateType,
                fileStream,
                originalFileName,
                contentType,
                sizeBytes),
            cancellationToken);

        if (fileError is not null)
        {
            return ServiceResult<DoctorCertificateDto>.Failure(
                ServiceError.ValidationFailed,
                fileError);
        }

        var savedFile = await SavePhysicalFileAsync(
            doctor.Id,
            fileStream,
            contentType,
            cancellationToken);

        try
        {
            var safeOriginalName = SanitizeOriginalFileName(originalFileName);

            await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;

                var certificate = new DoctorCertificate
                {
                    Id = savedFile.CertificateId,
                    DoctorProfileId = doctor.Id,
                    CertificateType = certificateType,
                    ReviewStatus = CertificateReviewStatus.Pending,
                    StorageKey = savedFile.StorageKey,
                    OriginalFileName = safeOriginalName,
                    ContentType = contentType.Trim(),
                    SizeBytes = savedFile.SizeBytes,
                    Sha256 = savedFile.Sha256,
                    UploadedAtUtc = now,
                    IsDeleted = false
                };

                await _unitOfWork.DoctorCertificates.AddAsync(certificate, ct);

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = doctorUserId,
                        Action = "DoctorCertificate.Uploaded",
                        EntityType = nameof(DoctorCertificate),
                        EntityId = savedFile.CertificateId.ToString(),
                        PatientProfileId = null,
                        OccurredAtUtc = now,
                        IpAddress = ipAddress,
                        Details = $"Uploaded {certificateType} ({savedFile.SizeBytes} bytes)."
                    },
                    ct);

                return true;
            }, cancellationToken);

            var saved = await _unitOfWork.DoctorCertificates.GetByIdAsync(
                savedFile.CertificateId,
                cancellationToken);

            return ServiceResult<DoctorCertificateDto>.Success(MapToDto(saved!));
        }
        catch
        {
            if (File.Exists(savedFile.PhysicalPath))
            {
                File.Delete(savedFile.PhysicalPath);
            }

            throw;
        }
    }

    public async Task<ServiceResult<IReadOnlyList<DoctorCertificateDto>>> GetMyCertificatesAsync(
        Guid doctorUserId,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            doctorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<IReadOnlyList<DoctorCertificateDto>>.Failure(
                ServiceError.NotFound,
                "Doctor profile was not found.");
        }

        var list = await _unitOfWork.DoctorCertificates.GetByDoctorProfileIdAsync(
            doctor.Id,
            cancellationToken);

        return ServiceResult<IReadOnlyList<DoctorCertificateDto>>.Success(
            list.Select(MapToDto).ToList());
    }

    public async Task<ServiceResult<IReadOnlyList<DoctorCertificateDto>>> GetDoctorCertificatesAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _unitOfWork.Doctors.GetByIdAsync(
            doctorProfileId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<IReadOnlyList<DoctorCertificateDto>>.Failure(
                ServiceError.NotFound,
                "Doctor was not found.");
        }

        var list = await _unitOfWork.DoctorCertificates.GetByDoctorProfileIdAsync(
            doctorProfileId,
            cancellationToken);

        return ServiceResult<IReadOnlyList<DoctorCertificateDto>>.Success(
            list.Select(MapToDto).ToList());
    }

    public async Task<ServiceResult<CertificateDownloadDto>> DownloadAsync(
        Guid actorUserId,
        string actorRole,
        Guid certificateId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var certificate = await _unitOfWork.DoctorCertificates.GetByIdAsync(
            certificateId,
            cancellationToken);

        if (certificate is null)
        {
            return ServiceResult<CertificateDownloadDto>.Failure(
                ServiceError.NotFound,
                "Doctor certificate was not found.");
        }

        if (!string.Equals(actorRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
                actorUserId,
                cancellationToken);

            if (doctor is null || doctor.Id != certificate.DoctorProfileId)
            {
                return ServiceResult<CertificateDownloadDto>.Failure(
                    ServiceError.Forbidden,
                    "You are not authorized to access this certificate.");
            }
        }

        var physicalPath = GetSafePhysicalPath(certificate.StorageKey);
        if (!File.Exists(physicalPath))
        {
            return ServiceResult<CertificateDownloadDto>.Failure(
                ServiceError.NotFound,
                "Stored certificate file was not found on the server.");
        }

        await _auditLogService.LogAsync(
            actorUserId,
            "DoctorCertificate.Downloaded",
            nameof(DoctorCertificate),
            certificate.Id.ToString(),
            null,
            ipAddress,
            null,
            cancellationToken);

        var stream = new FileStream(
            physicalPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);

        return ServiceResult<CertificateDownloadDto>.Success(
            new CertificateDownloadDto(
                stream,
                certificate.ContentType,
                certificate.OriginalFileName));
    }

    public async Task<ServiceResult<DoctorCertificateDto>> ReviewAsync(
        Guid adminUserId,
        Guid certificateId,
        bool isApproved,
        string? notes,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        string? cleanNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        if (!isApproved)
        {
            if (string.IsNullOrWhiteSpace(cleanNotes) || cleanNotes.Length < 3)
            {
                return ServiceResult<DoctorCertificateDto>.Failure(
                    ServiceError.ValidationFailed,
                    "A rejection reason of at least 3 characters is required.");
            }

            if (cleanNotes.Length > 300)
            {
                cleanNotes = cleanNotes[..300];
            }
        }
        else if (cleanNotes is { Length: > 300 })
        {
            cleanNotes = cleanNotes[..300];
        }

        var certificate = await _unitOfWork.DoctorCertificates.GetByIdAsync(
            certificateId,
            cancellationToken);

        if (certificate is null)
        {
            return ServiceResult<DoctorCertificateDto>.Failure(
                ServiceError.NotFound,
                "Doctor certificate was not found.");
        }

        var targetStatus = isApproved
            ? CertificateReviewStatus.Approved
            : CertificateReviewStatus.Rejected;

        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var now = DateTime.UtcNow;

            certificate.ReviewStatus = targetStatus;
            certificate.ReviewNotes = cleanNotes;
            certificate.ReviewedByUserId = adminUserId;
            certificate.ReviewedAtUtc = now;

            await _unitOfWork.AuditLogs.AddAsync(
                new AuditLog
                {
                    ActorUserId = adminUserId,
                    Action = $"DoctorCertificate.{targetStatus}",
                    EntityType = nameof(DoctorCertificate),
                    EntityId = certificate.Id.ToString(),
                    PatientProfileId = null,
                    OccurredAtUtc = now,
                    IpAddress = ipAddress,
                    Details = cleanNotes
                },
                ct);

            await _unitOfWork.AddNotificationAsync(
                new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = certificate.Doctor.UserId,
                    AppointmentId = null,
                    Channel = NotificationChannel.InApp,
                    Status = NotificationStatus.Sent,
                    Type = isApproved ? "DoctorCertificateApproved" : "DoctorCertificateRejected",
                    Payload = "{}",
                    DedupKey = $"doctor-cert:{certificate.Id}:{targetStatus}:{Guid.NewGuid():N}",
                    ScheduledAtUtc = now,
                    SentAtUtc = now,
                    CreatedAtUtc = now
                },
                ct);

            return true;
        }, cancellationToken);

        var updated = await _unitOfWork.DoctorCertificates.GetByIdAsync(
            certificateId,
            cancellationToken);

        return ServiceResult<DoctorCertificateDto>.Success(MapToDto(updated!));
    }

    public async Task<ServiceResult<bool>> DeleteAsync(
        Guid doctorUserId,
        Guid certificateId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
            doctorUserId,
            cancellationToken);

        if (doctor is null)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.NotFound,
                "Doctor profile was not found.");
        }

        var certificate = await _unitOfWork.DoctorCertificates.GetByIdAsync(
            certificateId,
            cancellationToken);

        if (certificate is null)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.NotFound,
                "Doctor certificate was not found.");
        }

        if (certificate.DoctorProfileId != doctor.Id)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.Forbidden,
                "You can only delete your own certificates.");
        }

        if (certificate.ReviewStatus == CertificateReviewStatus.Approved)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.Conflict,
                "Approved certificates cannot be deleted.");
        }

        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var now = DateTime.UtcNow;
            certificate.IsDeleted = true;

            await _unitOfWork.AuditLogs.AddAsync(
                new AuditLog
                {
                    ActorUserId = doctorUserId,
                    Action = "DoctorCertificate.Deleted",
                    EntityType = nameof(DoctorCertificate),
                    EntityId = certificate.Id.ToString(),
                    PatientProfileId = null,
                    OccurredAtUtc = now,
                    IpAddress = ipAddress,
                    Details = "Doctor soft-deleted a pending/rejected certificate."
                },
                ct);

            return true;
        }, cancellationToken);

        return ServiceResult<bool>.Success(true);
    }

    private static async Task<string?> ValidateFileInputAsync(
        CertificateFileInput input,
        CancellationToken cancellationToken)
    {
        if (input.SizeBytes <= 0 || input.SizeBytes > MaxFileSizeBytes)
        {
            return "File size must be between 1 byte and 10 MB.";
        }

        if (string.IsNullOrWhiteSpace(input.ContentType) ||
            !AllowedContentTypes.Contains(input.ContentType))
        {
            return "Only PDF, JPEG, and PNG files are allowed.";
        }

        if (!await HasValidMagicBytesAsync(input.FileStream, input.ContentType, cancellationToken))
        {
            return "File content does not match the declared file type.";
        }

        return null;
    }

    private async Task<(Guid CertificateId, string StorageKey, string PhysicalPath, long SizeBytes, string Sha256)>
        SavePhysicalFileAsync(
            Guid doctorProfileId,
            Stream fileStream,
            string contentType,
            CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_storageRoot);

        var certificateId = Guid.NewGuid();
        var safeExtension = ExtensionMap[contentType];
        var storageKey = $"{doctorProfileId:N}/{certificateId:N}{safeExtension}";
        var physicalPath = GetSafePhysicalPath(storageKey);

        Directory.CreateDirectory(Path.GetDirectoryName(physicalPath)!);

        long actualBytesWritten = 0;

        try
        {
            using var sha256 = SHA256.Create();
            await using (var destination = new FileStream(
                physicalPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true))
            {
                var buffer = new byte[81920];
                int bytesRead;

                while ((bytesRead = await fileStream.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    actualBytesWritten += bytesRead;
                    if (actualBytesWritten > MaxFileSizeBytes)
                    {
                        throw new InvalidOperationException("Uploaded stream exceeded 10 MB limit.");
                    }

                    sha256.TransformBlock(buffer, 0, bytesRead, null, 0);
                    await destination.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                }

                sha256.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                var sha256Hex = Convert.ToHexString(sha256.Hash!).ToLowerInvariant();

                return (certificateId, storageKey, physicalPath, actualBytesWritten, sha256Hex);
            }
        }
        catch
        {
            if (File.Exists(physicalPath))
            {
                File.Delete(physicalPath);
            }

            throw;
        }
    }

    private string GetSafePhysicalPath(string storageKey)
    {
        var relativePath = storageKey.Replace('/', Path.DirectorySeparatorChar);
        var combined = Path.GetFullPath(Path.Combine(_storageRoot, relativePath));
        var rootFullPath = Path.GetFullPath(_storageRoot);

        if (!combined.StartsWith(rootFullPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Invalid storage key path.");
        }

        return combined;
    }

    private static string SanitizeOriginalFileName(string originalFileName)
    {
        var fileNameOnly = Path.GetFileName(originalFileName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(fileNameOnly))
        {
            return "certificate";
        }

        return fileNameOnly.Length > 200
            ? fileNameOnly[..200]
            : fileNameOnly;
    }

    private static async Task<bool> HasValidMagicBytesAsync(
        Stream stream,
        string contentType,
        CancellationToken cancellationToken)
    {
        if (!stream.CanSeek)
        {
            return false;
        }

        var header = new byte[4];
        var read = await stream.ReadAsync(header.AsMemory(0, 4), cancellationToken);
        stream.Position = 0;

        if (read < 3)
        {
            return false;
        }

        if (contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            return read >= 4 &&
                   header[0] == 0x25 &&
                   header[1] == 0x50 &&
                   header[2] == 0x44 &&
                   header[3] == 0x46;
        }

        if (contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
        {
            return read >= 4 &&
                   header[0] == 0x89 &&
                   header[1] == 0x50 &&
                   header[2] == 0x4E &&
                   header[3] == 0x47;
        }

        if (contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0xFF &&
                   header[1] == 0xD8 &&
                   header[2] == 0xFF;
        }

        return false;
    }

    private static DoctorCertificateDto MapToDto(DoctorCertificate certificate)
    {
        return new DoctorCertificateDto(
            certificate.Id,
            certificate.DoctorProfileId,
            certificate.Doctor?.User?.FullName ?? "Unknown",
            certificate.CertificateType.ToString(),
            certificate.ReviewStatus.ToString(),
            certificate.ReviewNotes,
            certificate.ReviewedByUser?.FullName,
            certificate.ReviewedAtUtc,
            certificate.OriginalFileName,
            certificate.ContentType,
            certificate.SizeBytes,
            certificate.Sha256,
            certificate.UploadedAtUtc);
    }
}

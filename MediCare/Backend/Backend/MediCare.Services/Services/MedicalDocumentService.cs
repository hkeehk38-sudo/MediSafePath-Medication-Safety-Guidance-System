using System.Security.Cryptography;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;
using MediCare.Services.Interfaces;

namespace MediCare.Services.Services;

public sealed class MedicalDocumentService : IMedicalDocumentService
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
    private readonly IAuditLogService _auditLogService;
    private readonly string _storageRoot;

    public MedicalDocumentService(
        IUnitOfWork unitOfWork,
        IAuditLogService auditLogService)
    {
        _unitOfWork = unitOfWork;
        _auditLogService = auditLogService;
        _storageRoot = Path.Combine(
            Directory.GetCurrentDirectory(),
            "App_Data",
            "MedicalDocuments");
    }

    public async Task<ServiceResult<MedicalDocumentDto>> UploadAsync(
        Guid actorUserId,
        string actorRole,
        Guid patientProfileId,
        Guid? medicalRecordId,
        Stream fileStream,
        string originalFileName,
        string contentType,
        long sizeBytes,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (sizeBytes <= 0 || sizeBytes > MaxFileSizeBytes)
        {
            return ServiceResult<MedicalDocumentDto>.Failure(
                ServiceError.ValidationFailed,
                "File size must be between 1 byte and 10 MB.");
        }

        if (string.IsNullOrWhiteSpace(contentType) ||
            !AllowedContentTypes.Contains(contentType))
        {
            return ServiceResult<MedicalDocumentDto>.Failure(
                ServiceError.ValidationFailed,
                "Only PDF, JPEG, and PNG files are allowed.");
        }

        var accessError = await AuthorizePatientAccessAsync(
            actorUserId,
            actorRole,
            patientProfileId,
            cancellationToken);

        if (accessError is not null)
        {
            return ServiceResult<MedicalDocumentDto>.Failure(
                accessError.Value.Error,
                accessError.Value.Message);
        }

        if (medicalRecordId.HasValue)
        {
            var record = await _unitOfWork.MedicalRecords.GetByIdAsync(
                medicalRecordId.Value,
                cancellationToken);

            if (record is null)
            {
                return ServiceResult<MedicalDocumentDto>.Failure(
                    ServiceError.NotFound,
                    "Linked medical record was not found.");
            }

            if (record.PatientProfileId != patientProfileId)
            {
                return ServiceResult<MedicalDocumentDto>.Failure(
                    ServiceError.ValidationFailed,
                    "Medical record does not belong to the specified patient.");
            }
        }

        if (!await HasValidMagicBytesAsync(fileStream, contentType, cancellationToken))
        {
            return ServiceResult<MedicalDocumentDto>.Failure(
                ServiceError.ValidationFailed,
                "File content does not match the declared file type.");
        }

        Directory.CreateDirectory(_storageRoot);

        var documentId = Guid.NewGuid();
        var safeExtension = ExtensionMap[contentType];
        var storageKey = $"{patientProfileId:N}/{documentId:N}{safeExtension}";
        var physicalPath = GetSafePhysicalPath(storageKey);

        Directory.CreateDirectory(Path.GetDirectoryName(physicalPath)!);

        string sha256Hex;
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
                sha256Hex = Convert.ToHexString(sha256.Hash!).ToLowerInvariant();
            }

            var safeOriginalName = SanitizeOriginalFileName(originalFileName);

            await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;

                var document = new MedicalDocument
                {
                    Id = documentId,
                    PatientProfileId = patientProfileId,
                    MedicalRecordId = medicalRecordId,
                    UploadedByUserId = actorUserId,
                    StorageKey = storageKey,
                    OriginalFileName = safeOriginalName,
                    ContentType = contentType.Trim(),
                    SizeBytes = actualBytesWritten,
                    Sha256 = sha256Hex,
                    UploadedAtUtc = now,
                    IsDeleted = false
                };

                await _unitOfWork.MedicalDocuments.AddAsync(document, ct);

                await _unitOfWork.AuditLogs.AddAsync(
                    new AuditLog
                    {
                        ActorUserId = actorUserId,
                        Action = "MedicalDocument.Uploaded",
                        EntityType = nameof(MedicalDocument),
                        EntityId = documentId.ToString(),
                        PatientProfileId = patientProfileId,
                        OccurredAtUtc = now,
                        IpAddress = ipAddress,
                        Details = $"Uploaded a document ({actualBytesWritten} bytes)."
                    },
                    ct);

                return true;
            }, cancellationToken);

            var saved = await _unitOfWork.MedicalDocuments.GetByIdAsync(
                documentId,
                cancellationToken);

            return ServiceResult<MedicalDocumentDto>.Success(MapToDto(saved!));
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

    public async Task<ServiceResult<IReadOnlyList<MedicalDocumentDto>>> GetPatientDocumentsAsync(
        Guid actorUserId,
        string actorRole,
        Guid patientProfileId,
        Guid? medicalRecordId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var accessError = await AuthorizePatientAccessAsync(
            actorUserId,
            actorRole,
            patientProfileId,
            cancellationToken);

        if (accessError is not null)
        {
            return ServiceResult<IReadOnlyList<MedicalDocumentDto>>.Failure(
                accessError.Value.Error,
                accessError.Value.Message);
        }

        var documents = await _unitOfWork.MedicalDocuments.GetForPatientAsync(
            patientProfileId,
            medicalRecordId,
            cancellationToken);

        await _auditLogService.LogAsync(
            actorUserId,
            "MedicalDocument.ListViewed",
            nameof(PatientProfile),
            patientProfileId.ToString(),
            patientProfileId,
            ipAddress,
            null,
            cancellationToken);

        var dtos = documents.Select(MapToDto).ToList();

        return ServiceResult<IReadOnlyList<MedicalDocumentDto>>.Success(dtos);
    }

    public async Task<ServiceResult<DocumentDownloadDto>> DownloadAsync(
        Guid actorUserId,
        string actorRole,
        Guid documentId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var document = await _unitOfWork.MedicalDocuments.GetByIdAsync(
            documentId,
            cancellationToken);

        if (document is null)
        {
            return ServiceResult<DocumentDownloadDto>.Failure(
                ServiceError.NotFound,
                "Medical document was not found.");
        }

        var accessError = await AuthorizePatientAccessAsync(
            actorUserId,
            actorRole,
            document.PatientProfileId,
            cancellationToken);

        if (accessError is not null)
        {
            return ServiceResult<DocumentDownloadDto>.Failure(
                accessError.Value.Error,
                accessError.Value.Message);
        }

        var physicalPath = GetSafePhysicalPath(document.StorageKey);
        if (!File.Exists(physicalPath))
        {
            return ServiceResult<DocumentDownloadDto>.Failure(
                ServiceError.NotFound,
                "Stored file was not found on the server.");
        }

        await _auditLogService.LogAsync(
            actorUserId,
            "MedicalDocument.Downloaded",
            nameof(MedicalDocument),
            document.Id.ToString(),
            document.PatientProfileId,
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

        return ServiceResult<DocumentDownloadDto>.Success(
            new DocumentDownloadDto(
                stream,
                document.ContentType,
                document.OriginalFileName));
    }

    public async Task<ServiceResult<bool>> DeleteAsync(
        Guid actorUserId,
        string actorRole,
        Guid documentId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var document = await _unitOfWork.MedicalDocuments.GetByIdAsync(
            documentId,
            cancellationToken);

        if (document is null)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.NotFound,
                "Medical document was not found.");
        }

        var canDelete = false;

       
        if (string.Equals(actorRole, "Patient", StringComparison.OrdinalIgnoreCase))
        {
            var patient = await _unitOfWork.Patients.GetByUserIdAsync(
                actorUserId,
                cancellationToken);

            canDelete = patient is not null && patient.Id == document.PatientProfileId;
        }
        else if (string.Equals(actorRole, "Doctor", StringComparison.OrdinalIgnoreCase))
        {
            canDelete = document.UploadedByUserId == actorUserId;
        }

        if (!canDelete)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.Forbidden,
                "You are not authorized to delete this document.");
        }

        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var now = DateTime.UtcNow;

            document.IsDeleted = true;

            await _unitOfWork.AuditLogs.AddAsync(
                new AuditLog
                {
                    ActorUserId = actorUserId,
                    Action = "MedicalDocument.Deleted",
                    EntityType = nameof(MedicalDocument),
                    EntityId = document.Id.ToString(),
                    PatientProfileId = document.PatientProfileId,
                    OccurredAtUtc = now,
                    IpAddress = ipAddress,
                    Details = "Soft-deleted a document."
                },
                ct);

            return true;
        }, cancellationToken);

        return ServiceResult<bool>.Success(true);
    }

    private async Task<(ServiceError Error, string Message)?> AuthorizePatientAccessAsync(
        Guid actorUserId,
        string actorRole,
        Guid patientProfileId,
        CancellationToken cancellationToken)
    {
        if (string.Equals(actorRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (string.Equals(actorRole, "Patient", StringComparison.OrdinalIgnoreCase))
        {
            var patient = await _unitOfWork.Patients.GetByUserIdAsync(
                actorUserId,
                cancellationToken);

            if (patient is null || patient.Id != patientProfileId)
            {
                return (
                    ServiceError.Forbidden,
                    "You can only access your own medical documents.");
            }

            return null;
        }

        if (string.Equals(actorRole, "Doctor", StringComparison.OrdinalIgnoreCase))
        {
            var doctor = await _unitOfWork.Doctors.GetByUserIdAsync(
                actorUserId,
                cancellationToken);

            if (doctor is null)
            {
                return (
                    ServiceError.Forbidden,
                    "Doctor profile was not found.");
            }

            var hasRelationship = await _unitOfWork.MedicalRecords
                .HasDoctorPatientRelationshipAsync(
                    doctor.Id,
                    patientProfileId,
                    cancellationToken);

            if (!hasRelationship)
            {
                return (
                    ServiceError.Forbidden,
                    "You do not have an active care relationship with this patient.");
            }

            return null;
        }

        return (ServiceError.Forbidden, "Access denied.");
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
            return "document";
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
                   header[0] == 0x25 && // %
                   header[1] == 0x50 && // P
                   header[2] == 0x44 && // D
                   header[3] == 0x46;   // F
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

    private static MedicalDocumentDto MapToDto(MedicalDocument document)
    {
        return new MedicalDocumentDto(
            document.Id,
            document.PatientProfileId,
            document.MedicalRecordId,
            document.UploadedByUserId,
            document.UploadedByUser?.FullName ?? "Unknown",
            document.OriginalFileName,
            document.ContentType,
            document.SizeBytes,
            document.Sha256,
            document.UploadedAtUtc);
    }
}
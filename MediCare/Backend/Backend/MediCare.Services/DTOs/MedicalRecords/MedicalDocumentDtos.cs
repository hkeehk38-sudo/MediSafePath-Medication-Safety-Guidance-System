namespace MediCare.Services.DTOs.MedicalRecords;

public sealed record MedicalDocumentDto(
    Guid Id,
    Guid PatientProfileId,
    Guid? MedicalRecordId,
    Guid UploadedByUserId,
    string UploadedByName,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    DateTime UploadedAtUtc);

public sealed record DocumentDownloadDto(
    Stream ContentStream,
    string ContentType,
    string OriginalFileName);

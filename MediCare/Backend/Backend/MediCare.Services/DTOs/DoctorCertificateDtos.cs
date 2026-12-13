using System.ComponentModel.DataAnnotations;
using MediCare.Data.Enums;

namespace MediCare.Services.DTOs.Doctors;

public sealed record DoctorCertificateDto(
    Guid Id,
    Guid DoctorProfileId,
    string DoctorFullName,
    string CertificateType,
    string ReviewStatus,
    string? ReviewNotes,
    string? ReviewedByName,
    DateTime? ReviewedAtUtc,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    DateTime UploadedAtUtc);

public sealed record CertificateDownloadDto(
    Stream Content,
    string ContentType,
    string FileName);

public sealed class ReviewCertificateRequest
{
    [StringLength(300)]
    public string? Notes { get; init; }
}

public sealed record CertificateFileInput(
    DoctorCertificateType CertificateType,
    Stream FileStream,
    string OriginalFileName,
    string ContentType,
    long SizeBytes);
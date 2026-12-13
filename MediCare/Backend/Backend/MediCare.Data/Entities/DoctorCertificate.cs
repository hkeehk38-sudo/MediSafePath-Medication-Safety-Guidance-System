using MediCare.Data.Enums;

namespace MediCare.Data.Entities;

public class DoctorCertificate
{
    public Guid Id { get; set; }
    public Guid DoctorProfileId { get; set; }

    public DoctorCertificateType CertificateType { get; set; }
    public CertificateReviewStatus ReviewStatus { get; set; } = CertificateReviewStatus.Pending;
    public string? ReviewNotes { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }

    public string StorageKey { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;

    public DateTime UploadedAtUtc { get; set; }
    public bool IsDeleted { get; set; }

    public DoctorProfile Doctor { get; set; } = null!;
    public ApplicationUser? ReviewedByUser { get; set; }
}

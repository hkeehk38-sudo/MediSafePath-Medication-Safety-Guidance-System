using MediCare.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediCare.Data.Configurations;

public sealed class DoctorCertificateConfiguration
    : IEntityTypeConfiguration<DoctorCertificate>
{
    public void Configure(EntityTypeBuilder<DoctorCertificate> builder)
    {
        builder.HasKey(x => x.Id);

        builder.HasIndex(x => x.StorageKey)
            .IsUnique();

        builder.HasIndex(x => x.DoctorProfileId);

        builder.Property(x => x.StorageKey)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.OriginalFileName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.ContentType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.Sha256)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.ReviewNotes)
            .HasMaxLength(300);

        builder.HasOne(x => x.Doctor)
            .WithMany(x => x.Certificates)
            .HasForeignKey(x => x.DoctorProfileId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ReviewedByUser)
            .WithMany()
            .HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
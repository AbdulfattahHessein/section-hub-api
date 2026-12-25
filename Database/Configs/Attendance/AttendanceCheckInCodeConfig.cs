using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Attendance;

internal sealed class AttendanceCheckInCodeConfig
    : IEntityTypeConfiguration<AttendanceCheckInCode>
{
    public void Configure(EntityTypeBuilder<AttendanceCheckInCode> builder)
    {
        builder.ToTable("AttendanceCheckInCodes");

        builder.Property(x => x.Token).IsRequired().HasMaxLength(32);
        builder.Property(x => x.PublicId).IsRequired().HasMaxLength(16);
        builder.HasIndex(x => x.PublicId);
        builder.Property(x => x.OpensAt).IsRequired();
        builder.Property(x => x.ExpiresAt).IsRequired();

        // The token is the only thing a phone sends, so it must resolve to one row.
        builder.HasIndex(x => x.Token).IsUnique();
        builder.HasIndex(x => new { x.ActualSectionSessionId, x.RevokedAt });

        builder
            .HasOne(x => x.Session)
            .WithMany()
            .HasForeignKey(x => x.ActualSectionSessionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.IssuedBy)
            .WithMany()
            .HasForeignKey(x => x.IssuedBy_Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Attendance;

internal sealed class AttendanceRecordConfig : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("AttendanceRecords");

        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.IsGuest).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.ExcusedReason).HasMaxLength(500);
        builder.Property(x => x.CheckInIp).HasMaxLength(45);
        builder
            .Property(x => x.Source)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(16)
            .HasDefaultValue(AttendanceSource.Manual);

        builder.HasIndex(x => new { x.ActualSectionSessionId, x.StudentId }).IsUnique();
        builder.HasIndex(x => x.StudentId);

        builder
            .HasOne(x => x.Session)
            .WithMany()
            .HasForeignKey(x => x.ActualSectionSessionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.HomeSection)
            .WithMany()
            .HasForeignKey(x => x.HomeSectionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

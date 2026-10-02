using Domain.Modules.Grading;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Grading;

internal sealed class StudentBonusRecordConfig : IEntityTypeConfiguration<StudentBonusRecord>
{
    public void Configure(EntityTypeBuilder<StudentBonusRecord> builder)
    {
        builder.ToTable("StudentBonusRecords");

        builder.Property(x => x.Points).IsRequired().HasPrecision(18, 2);
        builder.Property(x => x.Reason).IsRequired().HasMaxLength(500);

        builder.HasIndex(x => new { x.StudentId, x.CourseOfferingId });

        builder
            .HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.CourseOffering)
            .WithMany()
            .HasForeignKey(x => x.CourseOfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.Session)
            .WithMany()
            .HasForeignKey(x => x.ActualSectionSessionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.AwardedBy)
            .WithMany()
            .HasForeignKey(x => x.AwardedBy_TA_Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

using Domain.Modules.Grading;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Grading;

internal sealed class StudentGradeRecordConfig : IEntityTypeConfiguration<StudentGradeRecord>
{
    public void Configure(EntityTypeBuilder<StudentGradeRecord> builder)
    {
        builder.ToTable("StudentGradeRecords");

        builder.Property(x => x.Score).IsRequired().HasPrecision(18, 2);
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.HasIndex(x => new { x.AssessmentItemId, x.StudentId }).IsUnique();
        builder.HasIndex(x => x.StudentId);

        builder
            .HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.Session)
            .WithMany()
            .HasForeignKey(x => x.ActualSectionSessionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.RecordedBy)
            .WithMany()
            .HasForeignKey(x => x.RecordedBy_TA_Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

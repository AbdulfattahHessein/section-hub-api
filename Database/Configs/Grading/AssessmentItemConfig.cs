using Domain.Modules.Grading;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Grading;

internal sealed class AssessmentItemConfig : IEntityTypeConfiguration<AssessmentItem>
{
    public void Configure(EntityTypeBuilder<AssessmentItem> builder)
    {
        builder.ToTable("AssessmentItems");

        builder.Property(x => x.Title).IsRequired().HasMaxLength(256);
        builder.Property(x => x.Category).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.MaxScore).IsRequired().HasPrecision(18, 2);

        builder
            .HasOne(x => x.CourseOffering)
            .WithMany()
            .HasForeignKey(x => x.CourseOfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.CurriculumWeek)
            .WithMany()
            .HasForeignKey(x => x.CurriculumWeekId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(x => x.GradeRecords)
            .WithOne(x => x.AssessmentItem)
            .HasForeignKey(x => x.AssessmentItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

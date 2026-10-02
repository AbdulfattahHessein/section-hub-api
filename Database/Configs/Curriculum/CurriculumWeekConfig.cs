using Domain.Modules.Curriculum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Curriculum;

internal sealed class CurriculumWeekConfig : IEntityTypeConfiguration<CurriculumWeek>
{
    public void Configure(EntityTypeBuilder<CurriculumWeek> builder)
    {
        builder.ToTable("CurriculumWeeks");

        builder.Property(x => x.WeekNumber).IsRequired();
        builder.Property(x => x.Title).IsRequired().HasMaxLength(256);
        builder.Property(x => x.Objectives).HasMaxLength(2000);
        builder.Property(x => x.IsPublished).IsRequired().HasDefaultValue(false);

        builder.HasIndex(x => new { x.CourseOfferingId, x.WeekNumber }).IsUnique();

        builder
            .HasOne(x => x.CourseOffering)
            .WithMany()
            .HasForeignKey(x => x.CourseOfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(x => x.Resources)
            .WithOne(x => x.CurriculumWeek)
            .HasForeignKey(x => x.CurriculumWeekId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Academic;

internal sealed class CourseOfferingConfig : IEntityTypeConfiguration<CourseOffering>
{
    public void Configure(EntityTypeBuilder<CourseOffering> builder)
    {
        builder.ToTable("CourseOfferings");

        builder.Property(x => x.YearWorkMaxScore).IsRequired().HasPrecision(18, 2);

        builder.HasIndex(x => new { x.CourseId, x.TermId }).IsUnique();

        builder
            .HasOne(x => x.Course)
            .WithMany(x => x.Offerings)
            .HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.Term)
            .WithMany(x => x.Offerings)
            .HasForeignKey(x => x.TermId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.LeadInstructor)
            .WithMany()
            .HasForeignKey(x => x.LeadInstructorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

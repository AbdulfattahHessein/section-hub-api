using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Sections;

internal sealed class SectionEnrollmentConfig : IEntityTypeConfiguration<SectionEnrollment>
{
    public void Configure(EntityTypeBuilder<SectionEnrollment> builder)
    {
        builder.ToTable("SectionEnrollments");

        builder.HasKey(x => new { x.SectionId, x.StudentId });

        builder
            .HasOne(x => x.Section)
            .WithMany(x => x.Enrollments)
            .HasForeignKey(x => x.SectionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

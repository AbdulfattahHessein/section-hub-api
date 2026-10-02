using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Sections;

internal sealed class AcademicCalendarExceptionConfig
    : IEntityTypeConfiguration<AcademicCalendarException>
{
    public void Configure(EntityTypeBuilder<AcademicCalendarException> builder)
    {
        builder.ToTable("AcademicCalendarExceptions");

        builder.Property(x => x.Date).IsRequired();
        builder.Property(x => x.Reason).IsRequired().HasMaxLength(500);
        builder.Property(x => x.Scope).IsRequired().HasConversion<string>().HasMaxLength(16);

        builder.HasIndex(x => new { x.TermId, x.Date }).IsUnique();

        builder
            .HasOne(x => x.Term)
            .WithMany()
            .HasForeignKey(x => x.TermId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

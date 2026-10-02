using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Academic;

internal sealed class TermConfig : IEntityTypeConfiguration<Term>
{
    public void Configure(EntityTypeBuilder<Term> builder)
    {
        builder.ToTable("Terms");

        builder.Property(x => x.TermType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.StartDate).IsRequired();
        builder.Property(x => x.EndDate).IsRequired();
        builder.Property(x => x.IsCurrent).IsRequired().HasDefaultValue(false);

        builder.HasIndex(x => new { x.AcademicYearId, x.TermType }).IsUnique();

        builder
            .HasMany(x => x.Offerings)
            .WithOne(x => x.Term)
            .HasForeignKey(x => x.TermId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

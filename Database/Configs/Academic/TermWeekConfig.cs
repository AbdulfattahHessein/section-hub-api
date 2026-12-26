using Domain.Modules.Academic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Academic;

internal sealed class TermWeekConfig : IEntityTypeConfiguration<TermWeek>
{
    public void Configure(EntityTypeBuilder<TermWeek> builder)
    {
        builder.ToTable("TermWeeks");

        builder.Property(x => x.WeekNumber).IsRequired();
        builder.Property(x => x.Type).IsRequired();
        builder.Property(x => x.StartDate).IsRequired();
        builder.Property(x => x.EndDate).IsRequired();

        // One row per week of a term: setting a type twice updates the same row.
        builder.HasIndex(x => new { x.TermId, x.WeekNumber }).IsUnique();

        builder
            .HasOne(x => x.Term)
            .WithMany()
            .HasForeignKey(x => x.TermId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

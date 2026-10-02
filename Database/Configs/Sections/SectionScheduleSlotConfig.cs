using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Sections;

internal sealed class SectionScheduleSlotConfig : IEntityTypeConfiguration<SectionScheduleSlot>
{
    public void Configure(EntityTypeBuilder<SectionScheduleSlot> builder)
    {
        builder.ToTable("SectionScheduleSlots");

        builder.Property(x => x.DayOfWeek).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.StartTime).IsRequired();
        builder.Property(x => x.EndTime).IsRequired();

        builder.HasIndex(x => new { x.VenueId, x.DayOfWeek });

        builder
            .HasOne(x => x.Venue)
            .WithMany()
            .HasForeignKey(x => x.VenueId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

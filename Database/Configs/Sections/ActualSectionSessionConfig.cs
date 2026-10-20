using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Sections;

internal sealed class ActualSectionSessionConfig : IEntityTypeConfiguration<ActualSectionSession>
{
    public void Configure(EntityTypeBuilder<ActualSectionSession> builder)
    {
        builder.ToTable("ActualSectionSessions");

        builder.Property(x => x.WeekNumber).IsRequired();
        builder.Property(x => x.Date).IsRequired();
        builder.Property(x => x.StartTime).IsRequired();
        builder.Property(x => x.EndTime).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ChangeReason).HasMaxLength(500);

        builder.HasIndex(x => new { x.SectionId, x.WeekNumber });
        builder.HasIndex(x => new { x.VenueId, x.Date });
        // Exact-date lookups (timetable grids, free-venue checks, day agenda)
        // filter by Date without a leading VenueId.
        builder.HasIndex(x => x.Date);

        builder
            .HasOne(x => x.Venue)
            .WithMany()
            .HasForeignKey(x => x.VenueId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.OriginalTA)
            .WithMany()
            .HasForeignKey(x => x.OriginalTA_Id)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.EffectiveTA)
            .WithMany()
            .HasForeignKey(x => x.EffectiveTA_Id)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.AttendanceEditReason).HasMaxLength(500);

        builder
            .HasOne(x => x.AttendanceClosedBy)
            .WithMany()
            .HasForeignKey(x => x.AttendanceClosedBy_Id)
            .OnDelete(DeleteBehavior.Restrict);

        // A self-reference cannot cascade here: SQL Server refuses a second cascade path to
        // this table, so the link is cleared by the delete handler before the original goes.
        builder
            .HasOne(x => x.MakeupFor)
            .WithMany(x => x.Makeups)
            .HasForeignKey(x => x.MakeupForSessionId)
            .OnDelete(DeleteBehavior.Restrict);

        // One makeup per session. SQL Server considers NULLs equal in a unique index, so the
        // index has to exclude the sessions that are not makeups.
        builder
            .HasIndex(x => x.MakeupForSessionId)
            .IsUnique()
            .HasFilter("[MakeupForSessionId] IS NOT NULL");
    }
}

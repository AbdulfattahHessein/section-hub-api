using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Sections;

internal sealed class SectionNoticeConfig : IEntityTypeConfiguration<SectionNotice>
{
    public void Configure(EntityTypeBuilder<SectionNotice> builder)
    {
        builder.ToTable("SectionNotices");

        builder.Property(x => x.Content).IsRequired().HasMaxLength(2000);

        builder.HasIndex(x => x.SectionId);
        builder.HasIndex(x => x.CurriculumWeekId);

        builder
            .HasOne(x => x.Section)
            .WithMany()
            .HasForeignKey(x => x.SectionId)
            .OnDelete(DeleteBehavior.Cascade);

        // The week is an optional link: deleting a week keeps the notice, it only
        // clears the reference so the notice becomes a general section announcement.
        builder
            .HasOne(x => x.CurriculumWeek)
            .WithMany()
            .HasForeignKey(x => x.CurriculumWeekId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(x => x.TA)
            .WithMany()
            .HasForeignKey(x => x.TA_Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

using Domain.Modules.Curriculum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Curriculum;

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

        builder
            .HasOne(x => x.CurriculumWeek)
            .WithMany()
            .HasForeignKey(x => x.CurriculumWeekId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.TA)
            .WithMany()
            .HasForeignKey(x => x.TA_Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Sections;

internal sealed class SectionStaffConfig : IEntityTypeConfiguration<SectionStaff>
{
    public void Configure(EntityTypeBuilder<SectionStaff> builder)
    {
        builder.ToTable("SectionStaff");

        builder.HasKey(x => new { x.SectionId, x.TA_UserId });
        builder.Property(x => x.IsPrimary).IsRequired().HasDefaultValue(false);

        builder
            .HasOne(x => x.Section)
            .WithMany(x => x.Staff)
            .HasForeignKey(x => x.SectionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.TA)
            .WithMany()
            .HasForeignKey(x => x.TA_UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

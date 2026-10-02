using Domain.Modules.Curriculum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Curriculum;

internal sealed class CurriculumResourceConfig : IEntityTypeConfiguration<CurriculumResource>
{
    public void Configure(EntityTypeBuilder<CurriculumResource> builder)
    {
        builder.ToTable("CurriculumResources");

        builder.Property(x => x.Title).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ResourceType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Url).IsRequired().HasMaxLength(2000);
        builder
            .Property(x => x.TargetAudience)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(16);

        builder.HasIndex(x => x.CurriculumWeekId);
    }
}

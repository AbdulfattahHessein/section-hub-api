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
        builder.Property(x => x.IsPublic).IsRequired().HasDefaultValue(true);

        builder.HasIndex(x => x.CurriculumWeekId);

        // One row per link and one row per name inside a week. A week that lists the same file
        // twice cannot be read: the student sees two identical buttons. Cross-week repeats stay
        // allowed on purpose, because one chapter can legitimately serve two weeks.
        builder.HasIndex(x => new { x.CurriculumWeekId, x.Url }).IsUnique();
        builder.HasIndex(x => new { x.CurriculumWeekId, x.Title }).IsUnique();
    }
}

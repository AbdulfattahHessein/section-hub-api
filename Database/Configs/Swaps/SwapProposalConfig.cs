using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Swaps;

internal sealed class SwapProposalConfig : IEntityTypeConfiguration<SwapProposal>
{
    public void Configure(EntityTypeBuilder<SwapProposal> builder)
    {
        builder.ToTable("SwapProposals");

        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);

        // Two approvals of the same proposal cannot both succeed.
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => new { x.CourseOfferingId, x.Status });

        builder
            .HasOne(x => x.CourseOffering)
            .WithMany()
            .HasForeignKey(x => x.CourseOfferingId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

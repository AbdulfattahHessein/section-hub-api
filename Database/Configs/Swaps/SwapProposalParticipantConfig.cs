using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Swaps;

internal sealed class SwapProposalParticipantConfig
    : IEntityTypeConfiguration<SwapProposalParticipant>
{
    public void Configure(EntityTypeBuilder<SwapProposalParticipant> builder)
    {
        builder.ToTable("SwapProposalParticipants");

        builder.HasKey(x => new { x.ProposalId, x.StudentId });

        builder.Property(x => x.Response).IsRequired().HasConversion<string>().HasMaxLength(16);

        builder
            .HasOne(x => x.Proposal)
            .WithMany(p => p.Participants)
            .HasForeignKey(x => x.ProposalId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.FromSection)
            .WithMany()
            .HasForeignKey(x => x.FromSectionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.ToSection)
            .WithMany()
            .HasForeignKey(x => x.ToSectionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

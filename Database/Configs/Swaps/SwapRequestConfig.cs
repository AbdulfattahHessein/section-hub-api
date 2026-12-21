using Domain.Modules.Swaps;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Swaps;

internal sealed class SwapRequestConfig : IEntityTypeConfiguration<SwapRequest>
{
    public void Configure(EntityTypeBuilder<SwapRequest> builder)
    {
        builder.ToTable("SwapRequests");

        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(16);

        builder.HasIndex(x => new
        {
            x.CourseOfferingId,
            x.Status,
            x.CreatedAt,
        });

        // One active request per student per offering, enforced by the database so
        // two simultaneous creates cannot both pass a handler-level check.
        builder
            .HasIndex(x => new { x.StudentId, x.CourseOfferingId }, "UX_SwapRequests_Student_Offering_Active")
            .IsUnique()
            .HasFilter("[Status] IN ('Pending', 'InProposal')");

        builder
            .HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.CourseOffering)
            .WithMany()
            .HasForeignKey(x => x.CourseOfferingId)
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

        builder
            .HasOne(x => x.Proposal)
            .WithMany(p => p.Requests)
            .HasForeignKey(x => x.ProposalId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

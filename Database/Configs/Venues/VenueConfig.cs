using Domain.Modules.Venues;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Venues;

internal sealed class VenueConfig : IEntityTypeConfiguration<Venue>
{
    public void Configure(EntityTypeBuilder<Venue> builder)
    {
        builder.ToTable("Venues");

        builder.Property(x => x.Name).IsRequired().HasMaxLength(128);
        builder.Property(x => x.VenueType).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Building).HasMaxLength(128);
        builder.Property(x => x.Floor).HasMaxLength(32);
        builder.Property(x => x.Capacity).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();

        builder.OwnsOne(
            x => x.LabDetails,
            b =>
            {
                b.Property(x => x.ComputersCount);
                b.Property(x => x.HasProjector).HasDefaultValue(false);
                b.Property(x => x.HasInternet).HasDefaultValue(false);
                b.Property(x => x.Notes).HasMaxLength(1000);
            }
        );
    }
}

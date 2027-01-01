using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Identity;

internal sealed class UserConfig : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.Property(x => x.Name).IsRequired().HasMaxLength(256);
        builder.Property(x => x.Email).IsRequired().HasMaxLength(320);
        builder.Property(x => x.PasswordHash).IsRequired();
        builder.Property(x => x.UniversityCode).HasMaxLength(50);
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder
            .Property(x => x.UserType)
            .IsRequired()
            .HasConversion(v => v.ToString(), v => Enum.Parse<UserType>(v))
            .HasMaxLength(32);

        builder.Property(x => x.OriginalEmail).HasMaxLength(320);
        builder.Property(x => x.OriginalUniversityCode).HasMaxLength(50);
        // A deleted account is found by the address it used to hold, so the trail needs its own
        // index: the live Email index only ever sees the freed value.
        builder.HasIndex(x => x.OriginalEmail);

        builder.HasIndex(x => x.Email).IsUnique();
        builder
            .HasIndex(x => x.UniversityCode)
            .IsUnique()
            .HasFilter("[UniversityCode] IS NOT NULL");

        builder
            .HasMany(x => x.UserRoles)
            .WithOne(x => x.User)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

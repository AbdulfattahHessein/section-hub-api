using Domain.Modules.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Notifications;

internal sealed class OutboxMessageConfig : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");

        // Polling query shape: WHERE Status = Pending ORDER BY CreatedAt —
        // without this index every poll is a full table scan.
        builder.HasIndex(x => new { x.Status, x.CreatedAt });
    }
}

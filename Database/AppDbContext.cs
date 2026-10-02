using Application.Database;
using Database.Extensions;
using Domain.Modules.Notifications;
using Domain.Notifications;
using Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Database;

internal sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options),
        IAppDbContext
{
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<Department> Departments { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.ApplyNewSequentialIdConfiguration();
        // modelBuilder.ApplySoftDeleteConfiguration();
    }
}

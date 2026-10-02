using Domain.Modules.Identity;
using Domain.Notifications;
using Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Application.Database;

public interface IAppDbContext : IDisposable
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    DbSet<TEntity> Set<TEntity>()
        where TEntity : class;
    DbSet<Notification> Notifications { get; }
    DbSet<Department> Departments { get; }

    public DatabaseFacade Database { get; }
}

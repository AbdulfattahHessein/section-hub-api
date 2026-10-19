using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;

namespace Application.Modules.Identity.Users;

public sealed class Deactivate(IAppDbContext context) : IResultRequestHandler<Deactivate.Command>
{
    public sealed record Command(Guid Id) : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var user = await context.Users.GetByIdAsync(command.Id, ct);

        user.IsActive = false;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}

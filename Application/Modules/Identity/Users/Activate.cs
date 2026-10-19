using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;

namespace Application.Modules.Identity.Users;

public sealed class Activate(IAppDbContext context) : IResultRequestHandler<Activate.Command>
{
    public sealed record Command(Guid Id) : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var user = await context.Users.GetByIdAsync(command.Id, ct);

        user.IsActive = true;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}

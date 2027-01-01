using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

/// <summary>
/// Deletes an account without deleting the history it is attached to.
/// </summary>
/// <remarks>
/// A wrong account — a typo in the address, a duplicate, a person who left — used to be a
/// permanent tenant: deactivating it kept the email and the university code reserved, so the
/// correct account could never be created. This pass frees both, ends every session, and leaves
/// the attendance, grades and enrollments exactly where they were. The identifiers it frees are
/// kept on the row, so a record can still be traced back to the person it belonged to.
/// </remarks>
public sealed class Delete(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<Delete.Command>
{
    public sealed record Command(Guid Id) : IResultRequest;

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var user = await context.Users.GetByIdAsync(command.Id, ct);

        if (user.DeletedAtUtc is not null)
            return User.Errors.NotFound(command.Id);

        // Locking yourself out is a support ticket at best, and deleting the last admin leaves
        // nobody able to create or restore an account. Both rules live in the domain so a test
        // can state them without a database; the handler only reads the facts they need.
        var isAdmin = await context.UserRoles.AnyAsync(
            x => x.UserId == user.Id && x.Role.Name == Role.Names.Admin,
            ct
        );
        var otherAdmins = isAdmin
            ? await context.UserRoles.CountAsync(
                x =>
                    x.UserId != user.Id
                    && x.Role.Name == Role.Names.Admin
                    && x.User.IsActive
                    && x.User.DeletedAtUtc == null,
                ct
            )
            : 0;

        var blocked = UserDeletion.BlockedBy(
            userContext.UserId,
            user.Id,
            isAdmin,
            otherAdmins
        );
        if (blocked is not null)
            return blocked;

        var now = DateTimeOffset.UtcNow;

        // Free the two identifiers so the same person can be added again straight away, and keep
        // the originals on the row: the records stay, and so does the way back to whose they were.
        user.OriginalEmail = user.Email;
        user.OriginalUniversityCode = user.UniversityCode;
        user.Email = $"deleted+{user.Id:N}@deleted.invalid";
        user.UniversityCode = null;

        user.IsActive = false;
        user.DeletedAtUtc = now;
        user.DeletedByUserId = userContext.UserId;

        // Every access token carries the version it was minted with, so this ends them all.
        user.TokenVersion++;

        // The rotating refresh tokens are rows, so they are ended here rather than left to expire.
        await context
            .RefreshTokens.Where(r => r.UserId == user.Id && r.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAt, now), ct);

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}

using Domain.Common;

namespace Domain.Modules.Identity;

/// <summary>
/// The two rules that stand between a delete request and a college with no way back in.
/// </summary>
/// <remarks>
/// Both used to be inline in the handler, which meant the only way to exercise them was a
/// database. They are decisions about a person and a count, so they live here where a test can
/// state them: an account cannot delete itself, and the last active admin cannot be deleted.
/// The caller supplies the facts it read; nothing here touches a context.
/// </remarks>
public static class UserDeletion
{
    /// <summary>
    /// Null when the delete may go ahead, otherwise the reason it may not.
    /// </summary>
    /// <param name="actorUserId">The signed-in account asking for the delete.</param>
    /// <param name="targetUserId">The account to delete.</param>
    /// <param name="targetIsAdmin">Whether the target holds the admin role.</param>
    /// <param name="otherActiveAdmins">
    /// Active, not-deleted admins other than the target. Only read when the target is an admin.
    /// </param>
    public static Error? BlockedBy(
        Guid actorUserId,
        Guid targetUserId,
        bool targetIsAdmin,
        int otherActiveAdmins
    )
    {
        // Locking yourself out is a support ticket at best, and the rule holds even when you are
        // the only admin: the last-admin rule is not an excuse to delete your own account.
        if (actorUserId == targetUserId)
            return User.Errors.CannotDeleteSelf();

        // Deleting the last admin leaves nobody able to create or restore an account.
        if (targetIsAdmin && otherActiveAdmins == 0)
            return User.Errors.LastAdmin();

        return null;
    }
}

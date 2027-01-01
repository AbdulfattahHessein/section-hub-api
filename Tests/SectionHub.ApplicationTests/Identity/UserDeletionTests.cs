using Domain.Modules.Identity;
using Xunit;

namespace SectionHub.ApplicationTests.Identity;

/// <summary>
/// Two rules keep a delete from locking the college out: an account cannot delete itself, and
/// the last active admin cannot be deleted. Both are decisions about a person and a count, so
/// they are stated here instead of being proved on the live site — where there is one admin and
/// a wrong delete cannot be undone.
/// </summary>
public sealed class UserDeletionTests
{
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    [Fact]
    public void You_cannot_delete_your_own_account()
    {
        var blocked = UserDeletion.BlockedBy(Actor, Actor, targetIsAdmin: false, otherActiveAdmins: 5);

        Assert.NotNull(blocked);
        Assert.Equal("User.CannotDeleteSelf", blocked!.Code);
        Assert.Equal("لا يمكنك حذف حسابك الحالي.", blocked.Description);
    }

    [Fact]
    public void Your_own_account_is_refused_even_when_you_are_the_only_admin()
    {
        // The last-admin rule must not become a way around the self-delete rule: the answer is
        // still "you cannot delete yourself", not "you are the last admin".
        var blocked = UserDeletion.BlockedBy(Actor, Actor, targetIsAdmin: true, otherActiveAdmins: 0);

        Assert.NotNull(blocked);
        Assert.Equal("User.CannotDeleteSelf", blocked!.Code);
    }

    [Fact]
    public void The_last_active_admin_cannot_be_deleted()
    {
        var blocked = UserDeletion.BlockedBy(Actor, Other, targetIsAdmin: true, otherActiveAdmins: 0);

        Assert.NotNull(blocked);
        Assert.Equal("User.LastAdmin", blocked!.Code);
        Assert.Equal("لا يمكن حذف آخر مدير نشط في النظام.", blocked.Description);
    }

    [Fact]
    public void An_admin_can_be_deleted_while_another_active_admin_remains()
    {
        var blocked = UserDeletion.BlockedBy(Actor, Other, targetIsAdmin: true, otherActiveAdmins: 1);

        Assert.Null(blocked);
    }

    [Fact]
    public void Anyone_who_is_not_an_admin_can_be_deleted()
    {
        var blocked = UserDeletion.BlockedBy(Actor, Other, targetIsAdmin: false, otherActiveAdmins: 0);

        Assert.Null(blocked);
    }

    [Fact]
    public void A_deleted_account_answers_with_an_unauthorized_error_not_a_missing_route()
    {
        // 404 on POST /api/auth/login reads as "this endpoint does not exist"; the account was
        // deleted, so the answer is 401 with the sentence that says who to call.
        var error = User.Errors.Deleted();

        Assert.IsType<Domain.Common.UnauthorizedError>(error);
        Assert.Equal("User.Deleted", error.Code);
        Assert.Equal("الحساب ده اتحذف — كلّم إدارة الكلية لو محتاج ترجع لحسابك.", error.Description);
    }
}

/// <summary>
/// The sheet's email column is a notices mailbox, never the login. The roster keeps them apart;
/// this states the half that follows — the address the sheet carried is what the settings row
/// holds, so a notice is copied there instead of to the generated address.
/// </summary>
public sealed class ImportedNotificationEmailTests
{
    [Fact]
    public void The_sheet_address_lands_on_the_notification_settings_row()
    {
        var studentId = Guid.NewGuid();
        const string sheetAddress = "mona@example.com";

        var settings = Domain.Modules.Notifications.UserNotificationSettings.CreateDefaultWithEmail(
            studentId,
            sheetAddress
        );

        Assert.Equal(studentId, settings.UserId);
        Assert.Equal(sheetAddress, settings.NotificationEmail);
    }
}

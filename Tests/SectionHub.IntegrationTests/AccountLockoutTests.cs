using System.Net;
using System.Net.Http.Json;
using Domain.Modules.Identity;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// The two ways an admin could lock the system out of itself: deactivating their own
/// account, or changing their own roles. Both are refused, and a second admin can still
/// do it for them.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class AccountLockoutTests(SectionHubFactory factory)
{
    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        const string password = "Lock@12345";
        var email = $"lock-{Guid.NewGuid():N}@sectionhub.local";

        var admin = await factory.LoginAsync();
        var created = await admin.PostAsJsonAsync(
            "/api/users",
            new
            {
                name = "Lock User",
                email,
                password,
                roleName = Role.Names.Student,
                userType = 1,
                universityCode = Guid.NewGuid().ToString("N")[..10],
            }
        );
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var attacker = factory.CreateClient();
        for (var i = 0; i < 5; i++)
            await attacker.PostAsJsonAsync(
                "/api/auth/login",
                new { email, password = "wrong-password" }
            );

        // Even the right password is refused while the lock lasts.
        var correct = await attacker.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password }
        );
        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
    }

    [Fact]
    public async Task An_admin_cannot_deactivate_their_own_account()
    {
        var client = await factory.LoginAsync();
        var me = await factory.DbAsync(db =>
            Task.FromResult(db.Users.Single(x => x.Email == SectionHubFactory.AdminEmail).Id)
        );

        var response = await client.PutAsJsonAsync($"/api/users/{me}/deactivate", new { });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        // Still able to work afterwards.
        var stillActive = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, stillActive.StatusCode);
    }

    [Fact]
    public async Task An_admin_cannot_change_their_own_roles()
    {
        var client = await factory.LoginAsync();
        var me = await factory.DbAsync(db =>
            Task.FromResult(db.Users.Single(x => x.Email == SectionHubFactory.AdminEmail).Id)
        );

        var response = await client.PutAsJsonAsync(
            $"/api/users/{me}/roles",
            new { id = me, roleNames = new[] { "طالب" } }
        );

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }
}

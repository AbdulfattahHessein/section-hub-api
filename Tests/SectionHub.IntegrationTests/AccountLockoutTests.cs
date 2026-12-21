using System.Net;
using System.Net.Http.Json;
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

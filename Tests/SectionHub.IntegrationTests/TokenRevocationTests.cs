using System.Net;
using System.Net.Http.Json;
using Domain.Modules.Identity;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// A token is bound to the account it was minted for: changing the password bumps the
/// version it carries, so every session issued before the change is refused.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class TokenRevocationTests(SectionHubFactory factory)
{
    [Fact]
    public async Task Changing_a_password_ends_the_sessions_issued_before_it()
    {
        const string firstPassword = "First@12345";
        const string secondPassword = "Second@12345";
        var email = $"it-{Guid.NewGuid():N}@sectionhub.local";

        var admin = await factory.LoginAsync();
        var created = await admin.PostAsJsonAsync(
            "/api/users",
            new
            {
                name = "IT User",
                email,
                password = firstPassword,
                roleName = Role.Names.Student,
                userType = 1,
                universityCode = Guid.NewGuid().ToString("N")[..10],
            }
        );
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var client = await factory.LoginAsync(email, firstPassword);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        var changed = await client.PostAsJsonAsync(
            "/api/auth/change-password",
            new { currentPassword = firstPassword, newPassword = secondPassword }
        );
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);

        // Same cookie, new credential version: refused.
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/auth/me")).StatusCode
        );

        var fresh = await factory.LoginAsync(email, secondPassword);
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync("/api/auth/me")).StatusCode);
    }
}

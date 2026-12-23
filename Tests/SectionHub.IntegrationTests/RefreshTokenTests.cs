using System.Net;
using System.Net.Http.Json;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// The refresh credential is single-use: every call rotates it, and a rotated token
/// that comes back is treated as stolen - the whole family is revoked.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class RefreshTokenTests(SectionHubFactory factory)
{
    [Fact]
    public async Task Refresh_rotates_the_token_and_a_replayed_one_ends_the_session()
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = SectionHubFactory.AdminEmail, password = SectionHubFactory.AdminPassword }
        );
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var first = RefreshCookie(login);

        var refreshed = await client.PostAsJsonAsync("/api/auth/refresh", new { });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);

        var second = RefreshCookie(refreshed);
        Assert.NotEqual(first, second);

        // Replaying the rotated token: refused, and the family dies with it.
        var replay = factory.CreateClient();
        replay.DefaultRequestHeaders.Add("Cookie", $"refresh_token={first}");
        var replayResponse = await replay.PostAsJsonAsync("/api/auth/refresh", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, replayResponse.StatusCode);

        // The token the legitimate client holds was revoked by the reuse detection.
        var afterReuse = await client.PostAsJsonAsync("/api/auth/refresh", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = SectionHubFactory.AdminEmail, password = SectionHubFactory.AdminPassword }
        );
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var refresh = RefreshCookie(login);

        var logout = await client.PostAsJsonAsync("/api/auth/logout", new { });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var replay = factory.CreateClient();
        replay.DefaultRequestHeaders.Add("Cookie", $"refresh_token={refresh}");
        var response = await replay.PostAsJsonAsync("/api/auth/refresh", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string RefreshCookie(HttpResponseMessage response)
    {
        var cookie = response
            .Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("refresh_token=", StringComparison.Ordinal));

        return cookie.Split(';')[0]["refresh_token=".Length..];
    }
}

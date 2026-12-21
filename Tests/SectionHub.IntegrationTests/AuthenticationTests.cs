using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// The front door: no cookie means no identity, a cookie means the claims the authorization
/// layer later trusts, and a wrong password is the same refusal as an unknown one.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class AuthenticationTests(SectionHubFactory factory)
{
    [Fact]
    public async Task An_anonymous_caller_is_challenged()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task An_admin_session_reads_its_own_identity()
    {
        var client = await factory.LoginAsync();

        var response = await client.GetAsync("/api/auth/me");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            SectionHubFactory.AdminEmail,
            json.RootElement.GetProperty("data").GetProperty("user").GetProperty("email").GetString()
        );
    }

    [Fact]
    public async Task A_wrong_password_is_refused()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = SectionHubFactory.AdminEmail, password = "not-the-password" }
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

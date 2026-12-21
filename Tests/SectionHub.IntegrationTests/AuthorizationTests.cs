using System.Net;
using System.Net.Http.Json;
using SectionHub.IntegrationTests.Infrastructure;
using Xunit;

namespace SectionHub.IntegrationTests;

/// <summary>
/// RBAC end to end: the attribute is only a name, the real answer comes from the database
/// through the policy provider, so it is asserted against a real login.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class AuthorizationTests(SectionHubFactory factory)
{
    [Fact]
    public async Task A_TA_cannot_create_a_venue_but_an_admin_can()
    {
        var ta = await factory.LoginAsync(SectionHubFactory.TAEmail);
        var payload = new { name = $"IT Venue {Guid.NewGuid():N}", venueType = 1, capacity = 10 };

        var denied = await ta.PostAsJsonAsync("/api/venues", payload);

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var admin = await factory.LoginAsync();
        var allowed = await admin.PostAsJsonAsync(
            "/api/venues",
            new { name = $"IT Venue {Guid.NewGuid():N}", venueType = 1, capacity = 10 }
        );

        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }
}

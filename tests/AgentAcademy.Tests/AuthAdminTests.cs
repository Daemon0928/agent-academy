using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AgentAcademy.Tests;

public class AuthAdminTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public AuthAdminTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private WebApplicationFactory<Program> WithOwnerPassword(string? password) =>
        _factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Database:Path", Path.Combine(Path.GetTempPath(), $"aa-auth-{Guid.NewGuid():N}.db"));
            b.UseSetting("Ai:Provider", "none");
            b.UseSetting("Owner:Password", password ?? "");
        });

    [Fact]
    public async Task Fresh_visitor_is_not_owner_and_sees_login_available()
    {
        var client = WithOwnerPassword("secret").CreateClient();

        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.False(me.GetProperty("isOwner").GetBoolean());
        Assert.True(me.GetProperty("ownerLoginAvailable").GetBoolean());
    }

    [Fact]
    public async Task Wrong_password_is_rejected_and_leaves_profile_unprivileged()
    {
        var client = WithOwnerPassword("secret").CreateClient();

        var bad = await client.PostAsJsonAsync("/api/auth/owner", new { password = "nope" });
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);

        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.False(me.GetProperty("isOwner").GetBoolean());
    }

    [Fact]
    public async Task Correct_password_promotes_profile_and_logout_demotes_it()
    {
        var client = WithOwnerPassword("secret").CreateClient(); // cookie container persists the profile

        var ok = await client.PostAsJsonAsync("/api/auth/owner", new { password = "secret" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.True(me.GetProperty("isOwner").GetBoolean());

        var loggedOut = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, loggedOut.StatusCode);

        var after = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.False(after.GetProperty("isOwner").GetBoolean());
    }

    [Fact]
    public async Task Owner_login_unconfigured_returns_503()
    {
        var client = WithOwnerPassword("").CreateClient();

        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.False(me.GetProperty("ownerLoginAvailable").GetBoolean());

        var attempt = await client.PostAsJsonAsync("/api/auth/owner", new { password = "anything" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, attempt.StatusCode);
    }

    [Fact]
    public async Task Admin_reload_requires_owner()
    {
        var client = WithOwnerPassword("secret").CreateClient();

        var forbidden = await client.PostAsync("/api/admin/reload", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Owner_can_reload_content_and_gets_counts()
    {
        var client = WithOwnerPassword("secret").CreateClient();
        await client.PostAsJsonAsync("/api/auth/owner", new { password = "secret" });

        var response = await client.PostAsync("/api/admin/reload", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        // The real /content directory is loaded, so all four phases must be present.
        Assert.True(result.GetProperty("phases").GetInt32() >= 4);
        Assert.True(result.GetProperty("questions").GetInt32() >= 100);
    }
}

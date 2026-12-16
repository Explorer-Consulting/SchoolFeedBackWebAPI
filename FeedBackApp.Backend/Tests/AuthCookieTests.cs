using FeedBackApp.Backend.Infrastructure.Middleware.Utils;
using FluentAssertions;

namespace Tests;

[TestFixture]
public class AuthCookieTests
{
    [Test]
    public void CreateSetCookieHeader_ContainsTheTokenAndTheRequiredAttributes()
    {
        var header = AuthCookie.CreateSetCookieHeader("abc.def.ghi");

        var parts = header.Split(';', StringSplitOptions.TrimEntries);
        parts[0].Should().Be("auth_token=abc.def.ghi");
        parts.Should().Contain(new[]
        {
            "HttpOnly",
            "Secure",
            "SameSite=None",
            // Without this, browsers that block third-party cookies (incognito, Safari)
            // drop the cookie, and self opt-in loops back to the login page.
            "Partitioned",
            "Path=/",
            "Max-Age=86400"
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void CreateSetCookieHeader_RejectsEmptyTokens(string token)
    {
        var act = () => AuthCookie.CreateSetCookieHeader(token);
        act.Should().Throw<ArgumentException>();
    }

    [Test]
    public void SelectToken_PrefersTheNewCookieOverAnOlderLegacyCookie()
    {
        // The browser sends the cookie of an earlier (e.g. admin) login first.
        var cookies = new[] { ("token", "old-admin-token"), ("auth_token", "new-student-token") };

        AuthCookie.SelectToken(cookies).Should().Be("new-student-token");
    }

    [Test]
    public void SelectToken_FallsBackToTheLegacyCookie()
    {
        // logins from before the change, and the validator mobile app
        AuthCookie.SelectToken(new[] { ("other", "x"), ("token", "legacy-token") }).Should().Be("legacy-token");
    }

    [Test]
    public void SelectToken_IgnoresEmptyValuesAndReturnsNullWithoutToken()
    {
        AuthCookie.SelectToken(new[] { ("auth_token", ""), ("token", "legacy-token") }).Should().Be("legacy-token");
        AuthCookie.SelectToken(new[] { ("other", "x") }).Should().BeNull();
        AuthCookie.SelectToken(Array.Empty<(string, string)>()).Should().BeNull();
    }
}

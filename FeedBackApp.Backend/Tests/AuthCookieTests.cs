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
        parts[0].Should().Be("token=abc.def.ghi");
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
    public void Name_MatchesTheCookieReadByTheMiddlewares()
    {
        AuthCookie.Name.Should().Be("token");
    }
}

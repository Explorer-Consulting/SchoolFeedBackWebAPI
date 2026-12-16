namespace FeedBackApp.Backend.Infrastructure.Middleware.Utils
{
    /// <summary>
    /// The authentication cookie that carries the JWT between the frontend and the API.
    /// </summary>
    /// <remarks>
    /// The frontend and the API are served from different sites (e.g. <c>*.azurestaticapps.net</c> and
    /// <c>*.azurewebsites.net</c>), so for the browser this is a third-party cookie. Browsers that block
    /// third-party cookies (Chrome/Edge incognito, Safari) drop a plain <c>SameSite=None</c> cookie, and
    /// every authenticated request then fails with 401 (e.g. self opt-in loops back to the login page).
    /// <para>
    /// The <c>Partitioned</c> attribute (CHIPS) stores the cookie per top-level site, which those browsers
    /// accept even when third-party cookies are blocked. <c>Partitioned</c> requires <c>Secure</c>.
    /// </para>
    /// </remarks>
    public static class AuthCookie
    {
        /// <summary>Name of the cookie that contains the JWT.</summary>
        public const string Name = "token";

        /// <summary>Lifetime of the cookie in seconds (24 hours).</summary>
        public const int MaxAgeSeconds = 86400;

        /// <summary>
        /// Builds the <c>Set-Cookie</c> header value for the given JWT.
        /// </summary>
        public static string CreateSetCookieHeader(string token)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(token);
            return $"{Name}={token}; HttpOnly; Secure; SameSite=None; Partitioned; Path=/; Max-Age={MaxAgeSeconds}";
        }
    }
}

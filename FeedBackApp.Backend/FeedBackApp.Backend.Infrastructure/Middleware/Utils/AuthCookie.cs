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
    /// <para>
    /// The partitioned cookie has a new name (<see cref="Name"/>). Browsers keep a cookie from an earlier
    /// login (non-partitioned, <see cref="LegacyName"/>) next to the partitioned one and send both; with the
    /// same name the middleware could pick the old one, possibly of another account or role (403).
    /// </para>
    /// </remarks>
    public static class AuthCookie
    {
        /// <summary>Name of the (partitioned) cookie that contains the JWT.</summary>
        public const string Name = "auth_token";

        /// <summary>
        /// Name of the cookie used before the cookie became partitioned. Still accepted when
        /// <see cref="Name"/> is missing: logins from before the change, and the validator mobile app,
        /// which sends the admin token in this cookie.
        /// </summary>
        public const string LegacyName = "token";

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

        /// <summary>
        /// Selects the JWT from the request cookies: the <see cref="Name"/> cookie if present,
        /// otherwise the <see cref="LegacyName"/> cookie. Returns <c>null</c> when neither is set.
        /// </summary>
        public static string? SelectToken(IEnumerable<(string Name, string Value)> cookies)
        {
            ArgumentNullException.ThrowIfNull(cookies);
            var list = cookies.ToList();

            return FirstValue(list, Name) ?? FirstValue(list, LegacyName);
        }

        private static string? FirstValue(List<(string Name, string Value)> cookies, string name) =>
            cookies.FirstOrDefault(c => c.Name == name && !string.IsNullOrWhiteSpace(c.Value)).Value;
    }
}

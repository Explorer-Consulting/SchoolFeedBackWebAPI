namespace FeedBackApp.Core.Localization
{
    /// <summary>
    /// Interface languages supported by the application (generated reports and report e-mails).
    /// <para>
    /// The codes match the language codes used by the frontend i18n setup (<c>hu</c>, <c>en</c>, <c>ro</c>, <c>de</c>).
    /// </para>
    /// </summary>
    public static class SupportedLanguages
    {
        public const string Hungarian = "hu";
        public const string English = "en";
        public const string Romanian = "ro";
        public const string German = "de";

        /// <summary>
        /// Language used when the caller does not specify one.
        /// Hungarian keeps the behavior of the application before localization was introduced.
        /// </summary>
        public const string Default = Hungarian;

        /// <summary>All supported language codes.</summary>
        public static IReadOnlyList<string> All { get; } = [Hungarian, English, Romanian, German];

        /// <summary>
        /// Normalizes a language code or tag (e.g. <c>"DE"</c>, <c>"de-AT"</c>, <c>"ro_RO"</c>) to a supported code.
        /// </summary>
        /// <param name="value">The language code or tag to normalize.</param>
        /// <param name="language">The supported language code, or <see cref="Default"/> when normalization fails.</param>
        /// <returns><c>true</c> when <paramref name="value"/> maps to a supported language.</returns>
        public static bool TryNormalize(string? value, out string language)
        {
            language = Default;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var code = value.Trim().Split('-', '_')[0].ToLowerInvariant();
            foreach (var supported in All)
            {
                if (supported == code)
                {
                    language = supported;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Returns the supported language code for <paramref name="value"/>,
        /// or <see cref="Default"/> when it is missing or not supported.
        /// </summary>
        public static string NormalizeOrDefault(string? value)
        {
            TryNormalize(value, out var language);
            return language;
        }
    }
}

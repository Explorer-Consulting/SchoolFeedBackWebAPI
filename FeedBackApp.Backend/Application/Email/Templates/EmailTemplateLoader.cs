using FeedBackApp.Core.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Application.Email.Templates;

/// <summary>
/// Loads email templates at application startup.
/// Templates are loaded once and cached in memory for optimal performance.
/// </summary>
/// <remarks>
/// <para>
/// The built-in templates (<see cref="DefaultEmailTemplates"/>) are always loaded first; the
/// <c>Email:Templates</c> configuration section can override any of them:
/// </para>
/// <code>
/// "Email": {
///   "Templates": {
///     "report-with-attachments": {
///       "Subject": "...",               // language-independent (legacy) override → default language (hu)
///       "Body": "...",
///       "de": { "Subject": "...", "Body": "...", "IsHtml": true }   // override for one language
///     }
///   }
/// }
/// </code>
/// <para>
/// The legacy (language-independent) form only overrides the default language, because existing
/// configurations were written in that language. Use the language sub-sections to customize the others.
/// </para>
/// </remarks>
public static class EmailTemplateLoader
{
    /// <summary>
    /// Loads the built-in email templates and applies the overrides from configuration.
    /// </summary>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="logger">Logger for tracking template loading.</param>
    /// <returns>The template catalog, loaded and ready to use.</returns>
    public static EmailTemplateCatalog LoadTemplates(
        IConfiguration configuration,
        ILogger logger)
    {
        var templates = DefaultEmailTemplates.Create()
            .ToDictionary(t => (t.TemplateId, t.Language));

        var templatesSection = configuration.GetSection("Email:Templates");

        if (!templatesSection.Exists())
        {
            logger.LogInformation("Email:Templates configuration section not found. Using built-in templates.");
            return new EmailTemplateCatalog(templates.Values);
        }

        foreach (var templateSection in templatesSection.GetChildren())
        {
            var templateId = templateSection.Key;

            // Legacy, language-independent definition.
            ApplyOverride(templates, templateSection, templateId, SupportedLanguages.Default, logger);

            // Language-specific definitions, e.g. Email:Templates:admin-summary:de.
            foreach (var language in SupportedLanguages.All)
            {
                ApplyOverride(templates, templateSection.GetSection(language), templateId, language, logger);
            }
        }

        return new EmailTemplateCatalog(templates.Values);
    }

    private static void ApplyOverride(
        Dictionary<(string TemplateId, string Language), EmailTemplate> templates,
        IConfigurationSection section,
        string templateId,
        string language,
        ILogger logger)
    {
        var subject = section["Subject"];
        var body = section["Body"];

        if (string.IsNullOrWhiteSpace(subject) && string.IsNullOrWhiteSpace(body))
        {
            return; // nothing configured for this template / language
        }

        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body))
        {
            logger.LogWarning(
                "Template '{TemplateId}' ({Language}) is missing Subject or Body in configuration. Keeping the built-in version.",
                templateId, language);
            return;
        }

        templates[(templateId, language)] = new EmailTemplate
        {
            TemplateId = templateId,
            Language = language,
            SubjectTemplate = subject,
            BodyTemplate = body,
            IsHtml = section.GetValue("IsHtml", true)
        };

        logger.LogInformation("Loaded email template from configuration: {TemplateId} ({Language})", templateId, language);
    }
}

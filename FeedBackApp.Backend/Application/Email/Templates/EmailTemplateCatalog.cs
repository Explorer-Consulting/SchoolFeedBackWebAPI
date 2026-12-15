using FeedBackApp.Core.Localization;

namespace Application.Email.Templates;

/// <summary>
/// In-memory collection of email templates, with one version per template and language.
/// Loaded once at startup by <see cref="EmailTemplateLoader"/>.
/// </summary>
public sealed class EmailTemplateCatalog
{
    private readonly Dictionary<string, EmailTemplate> _templates = new(StringComparer.OrdinalIgnoreCase);

    public EmailTemplateCatalog(IEnumerable<EmailTemplate> templates)
    {
        ArgumentNullException.ThrowIfNull(templates);
        foreach (var template in templates)
        {
            _templates[Key(template.TemplateId, template.Language)] = template;
        }
    }

    /// <summary>Identifiers of all templates in the catalog.</summary>
    public IReadOnlyCollection<string> TemplateIds =>
        _templates.Values.Select(t => t.TemplateId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>All template versions in the catalog.</summary>
    public IReadOnlyCollection<EmailTemplate> All => _templates.Values;

    /// <summary>
    /// Finds the template version for <paramref name="templateId"/> in <paramref name="language"/>.
    /// Falls back to the default language (<see cref="SupportedLanguages.Default"/>) and then to English
    /// when the requested language has no version of the template.
    /// </summary>
    public bool TryGet(string templateId, string? language, out EmailTemplate template)
    {
        var candidates = new[]
        {
            SupportedLanguages.NormalizeOrDefault(language),
            SupportedLanguages.Default,
            SupportedLanguages.English
        };

        foreach (var candidate in candidates)
        {
            if (_templates.TryGetValue(Key(templateId, candidate), out var found))
            {
                template = found;
                return true;
            }
        }

        template = null!;
        return false;
    }

    private static string Key(string templateId, string language) => $"{templateId}|{language}";
}

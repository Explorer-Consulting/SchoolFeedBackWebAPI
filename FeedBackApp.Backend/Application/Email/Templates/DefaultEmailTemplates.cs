using FeedBackApp.Core.Localization;

namespace Application.Email.Templates;

/// <summary>
/// Built-in email templates, used when the configuration does not override them
/// (see <see cref="EmailTemplateLoader"/>).
/// <para>
/// The report emails (<c>report-with-attachments</c>, <c>admin-summary</c>) are available in every
/// supported language. The survey invitation and OTP emails are not part of the report localization
/// yet, so they only have a default-language version.
/// </para>
/// </summary>
public static class DefaultEmailTemplates
{
    public const string SurveyInvitation = "survey-invitation";
    public const string ReportWithAttachments = "report-with-attachments";
    public const string AdminSummary = "admin-summary";
    public const string OtpAuthentication = "otp-authentication";

    public static IReadOnlyList<EmailTemplate> Create() =>
    [
        // ---------- Survey invitation (students) ----------
        Template(SurveyInvitation, SupportedLanguages.Hungarian,
            "Kérdőív meghívó: {{SurveyName}}",
            @"Kedves diák,<br/><br/>
Kérünk töltsd ki a <b>{{SurveyName}}</b> nevű kérdőívet, és adj visszajelzést a tanáraidnak.<br/><br/>
<a href=""{{FrontendUrl}}"">Kattints ide, hogy elkezdd a kérdőívek kitöltését</a>"),

        // ---------- Report email (teachers) ----------
        Template(ReportWithAttachments, SupportedLanguages.Hungarian,
            "Kérdőív eredmények: {{SurveyName}}",
            @"Kedves tanár,<br/><br/>
Csatolva megtalálja a(z) <b>{{SurveyName}}</b> kérdőív összesített eredményeit."),
        Template(ReportWithAttachments, SupportedLanguages.English,
            "Questionnaire results: {{SurveyName}}",
            @"Dear teacher,<br/><br/>
Please find attached the aggregated results of the <b>{{SurveyName}}</b> questionnaire."),
        Template(ReportWithAttachments, SupportedLanguages.Romanian,
            "Rezultatele chestionarului: {{SurveyName}}",
            @"Stimate cadru didactic,<br/><br/>
Atașat găsiți rezultatele agregate ale chestionarului <b>{{SurveyName}}</b>."),
        Template(ReportWithAttachments, SupportedLanguages.German,
            "Ergebnisse des Fragebogens: {{SurveyName}}",
            @"Sehr geehrte Lehrperson,<br/><br/>
im Anhang finden Sie die zusammengefassten Ergebnisse des Fragebogens <b>{{SurveyName}}</b>."),

        // ---------- Summary email (administrators / heads of institution) ----------
        Template(AdminSummary, SupportedLanguages.Hungarian,
            "Igazgatói összesítés: {{SurveyName}}",
            @"Kedves intézményvezető,<br/><br/>
Csatoltuk a(z) <b>{{SurveyName}}</b> kérdőív összesített eredményeit."),
        Template(AdminSummary, SupportedLanguages.English,
            "Summary for the head of institution: {{SurveyName}}",
            @"Dear head of institution,<br/><br/>
Please find attached the aggregated results of the <b>{{SurveyName}}</b> questionnaire."),
        Template(AdminSummary, SupportedLanguages.Romanian,
            "Rezumat pentru conducerea instituției: {{SurveyName}}",
            @"Stimată conducere a instituției,<br/><br/>
Atașat găsiți rezultatele agregate ale chestionarului <b>{{SurveyName}}</b>."),
        Template(AdminSummary, SupportedLanguages.German,
            "Zusammenfassung für die Institutionsleitung: {{SurveyName}}",
            @"Sehr geehrte Institutionsleitung,<br/><br/>
im Anhang finden Sie die zusammengefassten Ergebnisse des Fragebogens <b>{{SurveyName}}</b>."),

        // ---------- One-time password ----------
        Template(OtpAuthentication, SupportedLanguages.Hungarian,
            "Bejelentkezési kód",
            @"Kedves felhasználó,<br/><br/>
Az alábbi egyszer használatos kóddal tud bejelentkezni a rendszerbe:<br/><br/>
<div style=""font-size: 24px; font-weight: bold; text-align: center; letter-spacing: 0.2em; padding: 20px; background-color: #f5f5f5; border-radius: 8px; margin: 20px 0;"">{{OtpCode}}</div><br/>
A kód 10 percig érvényes. Ha nem ön kezdeményezte a bejelentkezést, kérjük hagyja figyelmen kívül az üzenetet.")
    ];

    private static EmailTemplate Template(string templateId, string language, string subject, string body) => new()
    {
        TemplateId = templateId,
        Language = language,
        SubjectTemplate = subject,
        BodyTemplate = body,
        IsHtml = true
    };
}

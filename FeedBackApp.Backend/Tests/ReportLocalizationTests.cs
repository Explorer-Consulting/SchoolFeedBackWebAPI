using System.Collections.Immutable;
using System.Reflection;
using Application.Email.Templates;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using FeedBackApp.Core.Localization;
using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;
using FeedBackApp.Core.ReportCompilerUtils.DocumentFormats;
using FeedBackApp.Core.ReportCompilerUtils.DomainMetadata;
using FeedBackApp.Core.ReportCompilerUtils.Localization;
using FeedBackApp.Core.ReportCompilerUtils.UtilityClasses;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests;

[TestFixture]
public class ReportLocalizationTests
{
    // User-provided values with special characters of all supported languages.
    // They must appear in the reports exactly as entered, whatever the report language is.
    private const string LikertQuestion = "Érthetően magyarázott-e a tanár? (ő, ű, ä, ö, ü, ß, ș, ț)";
    private const string ChoiceQuestion = "Welche Übung war die schönste? Ce lecție ți-a plăcut?";
    private const string OptionA = "Mathematik und Größen";
    private const string OptionB = "Științe și țări";
    private const string OptionC = "Őszi tűzoltó";
    private const string OpenEndedAnswer = "Grüße aus Brașov – köszönöm a sok érdekes órát!";
    private const string InstitutionName = "Școala Gimnazială Bolyai Farkas";
    private const string SubjectName = "Földrajz – Geografie";

    [OneTimeSetUp]
    public void SetUpQuestPdf()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

        // Fail the PDF tests when a character (e.g. ő, ű, ä, ß, ș, ț) is missing from the fonts,
        // instead of silently rendering an empty box.
        QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = true;
    }

    // ---------- Language handling ----------

    [TestCase("hu", "hu")]
    [TestCase("EN", "en")]
    [TestCase("de-AT", "de")]
    [TestCase("ro_RO", "ro")]
    [TestCase(" de ", "de")]
    public void TryNormalize_AcceptsSupportedLanguages(string input, string expected)
    {
        SupportedLanguages.TryNormalize(input, out var language).Should().BeTrue();
        language.Should().Be(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("fr")]
    [TestCase("xx-YY")]
    public void TryNormalize_RejectsMissingOrUnsupportedLanguages(string? input)
    {
        SupportedLanguages.TryNormalize(input, out var language).Should().BeFalse();
        language.Should().Be(SupportedLanguages.Default);
    }

    [Test]
    public void For_ReturnsTheTextsOfTheRequestedLanguage()
    {
        foreach (var language in SupportedLanguages.All)
        {
            ReportTexts.For(language).LanguageCode.Should().Be(language);
        }

        ReportTexts.For("fr").LanguageCode.Should().Be(SupportedLanguages.Default);
        ReportTexts.For(null).LanguageCode.Should().Be(SupportedLanguages.Default);
    }

    [Test]
    public void AllLanguages_HaveEveryTextFilledIn()
    {
        var properties = typeof(ReportTexts)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(string))
            .ToList();

        ReportTexts.All.Select(t => t.LanguageCode).Should().BeEquivalentTo(SupportedLanguages.All);

        foreach (var texts in ReportTexts.All)
        {
            foreach (var property in properties)
            {
                var value = (string?)property.GetValue(texts);
                value.Should().NotBeNullOrWhiteSpace($"{texts.LanguageCode}.{property.Name} must be translated");
            }

            texts.AdminReportTitleFormat.Should().Contain("{0}");
            texts.TeacherEmailFormat.Should().Contain("{0}");
            texts.SubjectFormat.Should().Contain("{0}");
            texts.DateCountFormat.Should().Contain("{0}");
            texts.ExcelEmptySheetName.Length.Should().BeLessThanOrEqualTo(31, "Excel sheet names are limited to 31 characters");
        }
    }

    [Test]
    public void NonHungarianLanguages_DoNotContainHungarianTexts()
    {
        var hungarianTexts = StringValues(ReportTexts.Hungarian)
            .Where(v => v.Any(c => "áéíóöőúüűÁÉÍÓÖŐÚÜŰ".Contains(c)))
            .ToHashSet();

        foreach (var texts in new[] { ReportTexts.English, ReportTexts.Romanian, ReportTexts.German })
        {
            StringValues(texts).Should().NotIntersectWith(hungarianTexts, texts.LanguageCode);
        }
    }

    [Test]
    public void QuestionTypeName_IsTranslatedForEveryQuestionType()
    {
        foreach (var texts in ReportTexts.All)
        {
            foreach (var type in Enum.GetValues<QuestionType>())
            {
                texts.QuestionTypeName(type).Should().NotBeNullOrWhiteSpace();
            }
            texts.QuestionTypeName(QuestionType.Date).Should().Be(texts.QuestionTypeDate);
        }
    }

    // ---------- Excel report ----------

    [TestCaseSource(nameof(Languages))]
    public async Task ExcelReport_UsesTheSelectedLanguageAndKeepsUserValues(string language)
    {
        var texts = ReportTexts.For(language);
        var excel = (await CompileAllAsync(language)).Single(d => d.Metadata.FileName.EndsWith(".xlsx"));

        SaveSample(excel, language);
        var cells = ReadExcelCellTexts(excel.Data);

        cells.Should().Contain(texts.ExcelQuestion);
        cells.Should().Contain(texts.ExcelOptionsLabel);
        cells.Should().Contain(texts.ExcelRowNumber);
        cells.Should().Contain(texts.ExcelSelectedOptions);
        cells.Should().Contain(texts.ExcelText);

        // user-provided values are unchanged, including special characters
        cells.Should().Contain(LikertQuestion);
        cells.Should().Contain(ChoiceQuestion);
        cells.Should().Contain(new[] { OptionA, OptionB, OptionC });
        cells.Should().Contain(OpenEndedAnswer);

        foreach (var other in ReportTexts.All.Where(t => t.LanguageCode != language))
        {
            if (other.ExcelQuestion != texts.ExcelQuestion)
                cells.Should().NotContain(other.ExcelQuestion, $"the {language} report must not contain {other.LanguageCode} labels");
        }
    }

    [TestCaseSource(nameof(Languages))]
    public async Task ExcelReport_WithoutQuestions_CreatesTranslatedEmptySheet(string language)
    {
        var texts = ReportTexts.For(language);
        var document = new ExcelReportDocument(Metadata("empty.xlsx"), texts);

        var bytes = await document.RenderDocument();

        using var stream = new MemoryStream(bytes);
        using var spreadsheet = SpreadsheetDocument.Open(stream, false);
        var sheet = spreadsheet.WorkbookPart!.Workbook.Sheets!.Elements<Sheet>().Single();
        sheet.Name!.Value.Should().Be(texts.ExcelEmptySheetName);
        ReadExcelCellTexts(bytes).Should().Contain(texts.ExcelNoData);
    }

    // ---------- PDF reports ----------

    [TestCaseSource(nameof(Languages))]
    public async Task PdfReports_AreGeneratedForEveryLanguage(string language)
    {
        var pdfs = (await CompileAllAsync(language))
            .Where(d => d.Metadata.FileName.EndsWith(".pdf"))
            .ToList();

        pdfs.Should().HaveCount(2, "one teacher report and one administrator report");
        pdfs.Should().ContainSingle(d => d is TeacherPDFReportDocument);
        pdfs.Should().ContainSingle(d => d is AdministratorPDFReportDocument);

        foreach (var pdf in pdfs)
        {
            pdf.Texts.LanguageCode.Should().Be(language);
            pdf.Data.Should().NotBeEmpty();
            System.Text.Encoding.ASCII.GetString(pdf.Data, 0, 5).Should().Be("%PDF-");
            SaveSample(pdf, language);
        }
    }

    [Test]
    public void ReportTexts_FormatUserValuesWithoutChangingThem()
    {
        foreach (var texts in ReportTexts.All)
        {
            texts.AdminReportTitle(InstitutionName).Should().Contain(InstitutionName);
            texts.Subject(SubjectName).Should().Contain(SubjectName);
            texts.TeacherEmail("tanár@iskola.ro").Should().Contain("tanár@iskola.ro");
        }

        ReportTexts.Hungarian.FormatDate(new DateOnly(2026, 12, 1)).Should().Be("2026.12.01.");
        ReportTexts.English.FormatDate(new DateOnly(2026, 12, 1)).Should().Be("2026-12-01");
        ReportTexts.German.FormatDate(new DateOnly(2026, 12, 1)).Should().Be("01.12.2026");
        ReportTexts.Romanian.FormatDate(new DateOnly(2026, 12, 1)).Should().Be("01.12.2026");
    }

    // ---------- Report e-mails ----------

    [TestCaseSource(nameof(Languages))]
    public void ReportEmailTemplates_ExistInEveryLanguage(string language)
    {
        var catalog = EmailTemplateLoader.LoadTemplates(new ConfigurationBuilder().Build(), NullLogger.Instance);

        foreach (var templateId in new[] { DefaultEmailTemplates.ReportWithAttachments, DefaultEmailTemplates.AdminSummary })
        {
            catalog.TryGet(templateId, language, out var template).Should().BeTrue();
            template.Language.Should().Be(language);
            template.SubjectTemplate.Should().Contain("{{SurveyName}}");
            template.BodyTemplate.Should().Contain("{{SurveyName}}");
        }
    }

    [Test]
    public async Task EmailTemplateService_RendersTheRequestedLanguageAndKeepsTheSurveyName()
    {
        var catalog = EmailTemplateLoader.LoadTemplates(new ConfigurationBuilder().Build(), NullLogger.Instance);
        var service = new EmailTemplateService(catalog, NullLogger<EmailTemplateService>.Instance);
        var tokens = new Dictionary<string, string> { ["SurveyName"] = ChoiceQuestion };

        var german = await service.RenderEmailAsync(DefaultEmailTemplates.ReportWithAttachments, "a@b.c", tokens, language: "de");
        var romanian = await service.RenderEmailAsync(DefaultEmailTemplates.AdminSummary, "a@b.c", tokens, language: "ro");
        var fallback = await service.RenderEmailAsync(DefaultEmailTemplates.AdminSummary, "a@b.c", tokens);

        german.Subject.Should().Be($"Ergebnisse des Fragebogens: {ChoiceQuestion}");
        german.Body.Should().Contain(ChoiceQuestion);
        romanian.Body.Should().Contain("Atașat găsiți");
        fallback.Subject.Should().StartWith("Igazgatói összesítés");
    }

    [Test]
    public void EmailTemplateCatalog_FallsBackToTheDefaultLanguage()
    {
        var catalog = EmailTemplateLoader.LoadTemplates(new ConfigurationBuilder().Build(), NullLogger.Instance);

        // the OTP e-mail only has a default-language version
        catalog.TryGet(DefaultEmailTemplates.OtpAuthentication, "de", out var otp).Should().BeTrue();
        otp.Language.Should().Be(SupportedLanguages.Default);

        catalog.TryGet("does-not-exist", "de", out _).Should().BeFalse();
    }

    [Test]
    public void EmailTemplateLoader_AppliesLegacyAndLanguageSpecificOverrides()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                // legacy, language-independent override → default language only
                ["Email:Templates:admin-summary:Subject"] = "Egyedi tárgy: {{SurveyName}}",
                ["Email:Templates:admin-summary:Body"] = "Egyedi szöveg",
                // language-specific override
                ["Email:Templates:admin-summary:de:Subject"] = "Eigener Betreff: {{SurveyName}}",
                ["Email:Templates:admin-summary:de:Body"] = "Eigener Text",
                // incomplete override is ignored
                ["Email:Templates:report-with-attachments:en:Subject"] = "Only a subject",
            })
            .Build();

        var catalog = EmailTemplateLoader.LoadTemplates(configuration, NullLogger.Instance);

        catalog.TryGet(DefaultEmailTemplates.AdminSummary, "hu", out var hu).Should().BeTrue();
        hu.SubjectTemplate.Should().Be("Egyedi tárgy: {{SurveyName}}");

        catalog.TryGet(DefaultEmailTemplates.AdminSummary, "de", out var de).Should().BeTrue();
        de.SubjectTemplate.Should().Be("Eigener Betreff: {{SurveyName}}");

        catalog.TryGet(DefaultEmailTemplates.AdminSummary, "ro", out var ro).Should().BeTrue();
        ro.SubjectTemplate.Should().StartWith("Rezumat");

        catalog.TryGet(DefaultEmailTemplates.ReportWithAttachments, "en", out var en).Should().BeTrue();
        en.SubjectTemplate.Should().Be("Questionnaire results: {{SurveyName}}");

        // templates that are not configured keep their built-in versions
        catalog.TryGet(DefaultEmailTemplates.OtpAuthentication, "hu", out _).Should().BeTrue();
    }

    // ---------- Helpers ----------

    private static IEnumerable<string> Languages() => SupportedLanguages.All;

    private static IEnumerable<string> StringValues(ReportTexts texts) =>
        typeof(ReportTexts)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(string) && p.Name != nameof(ReportTexts.LanguageCode))
            .Select(p => (string)p.GetValue(texts)!);

    private static ReportMetadata Metadata(string fileName) => new()
    {
        MimeType = "application/octet-stream",
        FileName = fileName,
        Author = "Tests",
        InstitutionName = InstitutionName,
        BLOB_URI = string.Empty
    };

    private static async Task<List<ReportDocument>> CompileAllAsync(string language)
    {
        var questions = ImmutableArray.Create(
            new QuestionTemplate
            {
                Id = "q1", Category = "C", Question = LikertQuestion, Type = QuestionType.LikertScaleOneToFive,
                Description = "1 = Deloc, 2 = Puțin, 3 = Részben, 4 = Ziemlich, 5 = Teljesen"
            },
            new QuestionTemplate
            {
                Id = "q2", Category = "C", Question = ChoiceQuestion, Type = QuestionType.MultinomialSingleChoice,
                AnswerOptions = [OptionA, OptionB, OptionC]
            },
            new QuestionTemplate
            {
                Id = "q3", Category = "C", Question = ChoiceQuestion + " (+)", Type = QuestionType.MultiNomialSingleChoiceOther,
                AnswerOptions = [OptionA, OptionB]
            },
            new QuestionTemplate
            {
                Id = "q4", Category = "C", Question = ChoiceQuestion + " (*)", Type = QuestionType.MultipleChoice,
                AnswerOptions = [OptionA, OptionB, OptionC]
            },
            new QuestionTemplate { Id = "q5", Category = "C", Question = "Vélemény / Meinung", Type = QuestionType.OpenEnded },
            new QuestionTemplate { Id = "q6", Category = "C", Question = "Hány óra? / Wie viele?", Type = QuestionType.Number },
            new QuestionTemplate { Id = "q7", Category = "C", Question = "Dátum / Dată", Type = QuestionType.Date },
            new QuestionTemplate
            {
                Id = "q8", Category = "C", Question = "Város / Oraș", Type = QuestionType.DropDown,
                DropDownItems = [new DropDownItem { Id = "bv", Label = "Brașov" }, new DropDownItem { Id = "mu", Label = "München" }]
            },
            new QuestionTemplate { Id = "q9", Category = "C", Question = "Üres kérdés / Leere Frage", Type = QuestionType.OpenEnded });

        var answers = new List<QuestionAnswer>
        {
            new() { QuestionId = "q1", Answer = "4" }, new() { QuestionId = "q1", Answer = "5" },
            new() { QuestionId = "q2", Answer = "1" }, new() { QuestionId = "q2", Answer = "2" },
            new() { QuestionId = "q3", Answer = "1" }, new() { QuestionId = "q3", Answer = "Altceva: șah" },
            new() { QuestionId = "q4", Answer = "1-3" }, new() { QuestionId = "q4", Answer = "2-3" },
            new() { QuestionId = "q5", Answer = OpenEndedAnswer },
            new() { QuestionId = "q6", Answer = "12.5" },
            new() { QuestionId = "q7", Answer = "2026-12-01" },
            new() { QuestionId = "q8", Answer = "bv" }, new() { QuestionId = "q8", Answer = "unknown" },
        };

        var rawData = ImmutableDictionary<Teacher, ImmutableArray<QuestionnaireSubmission>>.Empty.Add(
            new Teacher("teacher@example.com", SubjectName),
            [new QuestionnaireSubmission { IsValidate = true, QuestionnaireResults = answers }]);

        var documents = new List<ReportDocument>();
        await foreach (var document in EvaluationReportCompiler.CompileReports(
            rawData, questions, Guid.NewGuid().ToString(), requireValidation: false, InstitutionName, ReportTexts.For(language)))
        {
            documents.Add(document);
        }
        return documents;
    }

    private static List<string> ReadExcelCellTexts(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var spreadsheet = SpreadsheetDocument.Open(stream, false);
        return spreadsheet.WorkbookPart!.WorksheetParts
            .SelectMany(p => p.Worksheet.Descendants<Cell>())
            .Select(c => c.InlineString?.InnerText ?? c.CellValue?.Text ?? string.Empty)
            .ToList();
    }

    /// <summary>
    /// Saves the generated report under the test output folder (ReportSamples/&lt;language&gt;/)
    /// so the special characters can also be checked visually.
    /// </summary>
    private static void SaveSample(ReportDocument document, string language)
    {
        var folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "ReportSamples", language);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, document.Metadata.FileName);
        File.WriteAllBytes(path, document.Data);
        TestContext.AddTestAttachment(path);
    }
}

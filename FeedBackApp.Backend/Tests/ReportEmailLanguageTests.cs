using Application.Email;
using Application.Email.Templates;
using Application.Services;
using Application.Services.Interfaces;
using FeedBackApp.Core.Email;
using FeedBackApp.Core.Email.Configuration;
using FeedBackApp.Core.Email.Models;
using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;
using FeedBackApp.Core.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests;

/// <summary>
/// Checks that the language selected when the report e-mails are requested is stored on the
/// queued entries and used when the nightly job sends them.
/// </summary>
[TestFixture]
public class ReportEmailLanguageTests
{
    private const string TeacherAddress = "teacher@example.com";
    private const string LeaderAddress = "leader@example.com";
    private const string SurveyTitle = "Fragebogen – Größe & Științe";

    [TestCase("de", "Ergebnisse des Fragebogens: ", "Zusammenfassung für die Institutionsleitung: ")]
    [TestCase("ro", "Rezultatele chestionarului: ", "Rezumat pentru conducerea instituției: ")]
    [TestCase("en", "Questionnaire results: ", "Summary for the head of institution: ")]
    [TestCase("hu", "Kérdőív eredmények: ", "Igazgatói összesítés: ")]
    public async Task ReportEmails_AreQueuedAndSentInTheSelectedLanguage(string language, string teacherSubject, string leaderSubject)
    {
        var (service, repository, sender, surveyId) = CreateService();

        await service.CompileReportEmailsAsync(surveyId, language);

        repository.Document!.EmailsToSendList.Should().HaveCount(2)
            .And.OnlyContain(e => e.Language == language);

        await service.SendEmailBatchAsync();

        sender.Sent.Should().HaveCount(2);
        sender.Sent.Single(m => m.To == TeacherAddress).Subject.Should().Be(teacherSubject + SurveyTitle);
        sender.Sent.Single(m => m.To == LeaderAddress).Subject.Should().Be(leaderSubject + SurveyTitle);
        repository.Document.EmailsToSendList.Should().BeEmpty("sent e-mails are removed from the queue");
    }

    [Test]
    public async Task ReportEmails_QueuedBeforeLocalization_UseTheDefaultLanguage()
    {
        var (service, repository, sender, surveyId) = CreateService();
        await service.CompileReportEmailsAsync(surveyId, "de");

        // entries stored before the "language" field existed are read back with Language = null
        foreach (var entry in repository.Document!.EmailsToSendList)
            entry.Language = null;

        await service.SendEmailBatchAsync();

        sender.Sent.Single(m => m.To == TeacherAddress).Subject.Should().StartWith("Kérdőív eredmények: ");
        repository.Document.EmailsToSendList.Should().BeEmpty();
    }

    [Test]
    public async Task ReportEmails_RequestedInTwoLanguages_AreBothSentAndRemoved()
    {
        var (service, repository, sender, surveyId) = CreateService();

        await service.CompileReportEmailsAsync(surveyId, "de");
        await service.CompileReportEmailsAsync(surveyId, "ro");
        await service.SendEmailBatchAsync();

        sender.Sent.Should().HaveCount(4);
        sender.Sent.Where(m => m.To == TeacherAddress).Select(m => m.Subject).Should().BeEquivalentTo(
            "Ergebnisse des Fragebogens: " + SurveyTitle,
            "Rezultatele chestionarului: " + SurveyTitle);
        repository.Document!.EmailsToSendList.Should().BeEmpty();
    }

    private static (EmailService Service, InMemoryEmailRepository Repository, CapturingEmailSender Sender, Guid SurveyId) CreateService()
    {
        var surveyId = Guid.NewGuid();
        var metadata = new SurveyMetadata
        {
            Id = surveyId,
            Title = SurveyTitle,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(1),
            Teachers = [new MetaTeacher { Email = TeacherAddress, Name = "Teacher" }]
        };

        var catalog = EmailTemplateLoader.LoadTemplates(new ConfigurationBuilder().Build(), NullLogger.Instance);
        var contentService = new EmailContentService(
            new EmailTemplateService(catalog, NullLogger<EmailTemplateService>.Instance),
            new NoReportFilesService(),
            NullLogger<EmailContentService>.Instance);

        var repository = new InMemoryEmailRepository();
        var sender = new CapturingEmailSender();
        var service = new EmailService(
            NullLogger<EmailService>.Instance,
            repository,
            new SingleSurveyQuestionnaireRepository(metadata),
            contentService,
            sender,
            new EmailConfiguration { LeaderEmails = LeaderAddress });

        return (service, repository, sender, surveyId);
    }

    private sealed class InMemoryEmailRepository : IEmailRepository
    {
        public EmailsToSend? Document { get; private set; }

        public Task<EmailsToSend?> GetEmailsDocumentAsync() => Task.FromResult(Document);

        public Task UpdateEmailsDocumentAsync(EmailsToSend doc)
        {
            Document = doc;
            return Task.CompletedTask;
        }
    }

    private sealed class CapturingEmailSender : IEmailSender
    {
        private readonly object _lock = new();
        public List<EmailMessage> Sent { get; } = [];

        public Task<bool> SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            lock (_lock) Sent.Add(message);
            return Task.FromResult(true);
        }
    }

    private sealed class NoReportFilesService : IReportService
    {
        private static readonly IReadOnlyList<(string FileName, byte[] Data)> NoFiles = [];

        public Task<IReadOnlyList<(string FileName, byte[] Data)>> DownloadAdminFilesByIdPrefixAsync(string idPrefix) => Task.FromResult(NoFiles);
        public Task<IReadOnlyList<(string FileName, byte[] Data)>> DownloadTeacherFilesByIdPrefixAsync(string teacherEmail, string idPrefix) => Task.FromResult(NoFiles);

        public Task CompileAndStore(string templateId, string language) => throw new NotSupportedException();
        public Task<byte[]> DownloadAdminAsync(string surveyId) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> ListAdminFileNamesByIdPrefixAsync(string idPrefix) => throw new NotSupportedException();
        public Task<byte[]> DownloadTeacherAsync(string teacherEmail, string surveyId, string? subject = null) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> ListTeacherFileNamesByIdPrefixAsync(string teacherEmail, string idPrefix) => throw new NotSupportedException();
    }

    private sealed class SingleSurveyQuestionnaireRepository(SurveyMetadata metadata) : IQuestionnaireRepository
    {
        public Task<SurveyMetadata?> GetSurveyMetadataAsync(Guid surveyId) =>
            Task.FromResult<SurveyMetadata?>(surveyId == metadata.Id ? metadata : null);

        public Task CompileAndSaveAsync(SurveyMetadata metadata) => throw new NotSupportedException();
        public Task<bool> DeleteSurveyMetadataAsync(Guid id) => throw new NotSupportedException();
        public Task<bool> DeleteQuestionnairesBySurveyIdAsync(Guid surveyId) => throw new NotSupportedException();
        public Task<bool> DeleteQuestionTemplateBySurveyIdAsync(Guid surveyId) => throw new NotSupportedException();
        public Task<List<SurveyMetadata>> GetSurveyMetadataForStudentAsync(string studentEmail) => throw new NotSupportedException();
        public Task<Questionnaire?> GetQuestionnaireByIdAsync(string id) => throw new NotSupportedException();
        public Task<Questionnaire?> GetQuestionnaireByIdWithTrackingAsync(string id) => throw new NotSupportedException();
        public Task<List<Questionnaire>> GetQuestionnairesForStudentAsync(Guid surveyId, string studentEmail) => throw new NotSupportedException();
        public Task<List<Questionnaire>> GetQuestionnairesByValidationTokenAsync(string validationToken) => throw new NotSupportedException();
        public Task<List<SurveyMetadata>> GetAllSurveyMetadata() => throw new NotSupportedException();
        public Task UpdateQuestionnaireAsync(Questionnaire questionnaire) => throw new NotSupportedException();
    }
}

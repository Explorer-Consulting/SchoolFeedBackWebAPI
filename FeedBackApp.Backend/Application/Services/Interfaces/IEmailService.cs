
namespace Application.Services.Interfaces;
public interface IEmailService
{
    Task<bool> SendEmailBatchAsync();
    /// <summary>
    /// Queues the report emails of a survey for teachers and administrators.
    /// </summary>
    /// <param name="surveyId">The survey identifier.</param>
    /// <param name="language">Language of the report emails (see <c>SupportedLanguages</c>).</param>
    Task CompileReportEmailsAsync(Guid surveyId, string language);
}
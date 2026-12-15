namespace Application.Services.Interfaces
{
    public interface IReportService
    {
        /// <summary>
        /// Compiles the reports of a questionnaire template in the given language and stores them.
        /// </summary>
        /// <param name="templateId">The questionnaire template id.</param>
        /// <param name="language">Language of the static report texts (see <c>SupportedLanguages</c>).</param>
        Task CompileAndStore(string templateId, string language);

        // Admin reports
        Task<byte[]> DownloadAdminAsync(string surveyId);
        Task<IReadOnlyList<string>> ListAdminFileNamesByIdPrefixAsync(string idPrefix);
        Task<IReadOnlyList<(string FileName, byte[] Data)>> DownloadAdminFilesByIdPrefixAsync(string idPrefix);

        Task<byte[]> DownloadTeacherAsync(string teacherEmail, string surveyId, string? subject = null);
        Task<IReadOnlyList<string>> ListTeacherFileNamesByIdPrefixAsync(string teacherEmail, string idPrefix);
        Task<IReadOnlyList<(string FileName, byte[] Data)>> DownloadTeacherFilesByIdPrefixAsync(string teacherEmail, string idPrefix);
    }
}

namespace FeedBackApp.Core.Repositories
{
    public interface IReportRepository
    {
        /// <summary>
        /// Compiles the evaluation reports of a questionnaire template and stores them in Blob Storage.
        /// </summary>
        /// <param name="questionTemplateID">Full template id (<c>questiontemplates_{surveyGuid}</c>).</param>
        /// <param name="language">Language of the static report texts (see <c>SupportedLanguages</c>).</param>
        Task CompileAndStoreEvaluationReports(string questionTemplateID, string language);
    }
}

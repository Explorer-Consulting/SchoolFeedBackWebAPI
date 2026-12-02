using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;

namespace FeedBackApp.Core.Repositories
{
    public interface ISuggestionRepository
    {
        Task<IReadOnlyList<DropDownSuggestion>> UpsertAsync(IEnumerable<DropDownSuggestion> suggestions);
        Task<IReadOnlyList<DropDownSuggestion>> GetBySurveyAsync(string surveyId, SuggestionStatus? status = null);
        Task<IReadOnlyList<DropDownSuggestion>> GetPendingGroupAsync(
            string surveyId,
            string questionId,
            string? parentItemId,
            string normalizedKey);
        Task<QuestionnaireTemplate?> GetTemplateAsync(string surveyId);
        Task AddDropDownItemAsync(string surveyId, string questionId, DropDownItem item);
        Task<int> RewriteQuestionnaireAnswersAsync(
            IEnumerable<string> questionnaireIds,
            string questionId,
            string newAnswer);
        Task UpdateStatusAsync(IEnumerable<string> suggestionIds, SuggestionStatus status);
        Task ReparentPendingChildrenAsync(
            string surveyId,
            IReadOnlyCollection<string> childQuestionIds,
            IReadOnlyList<DropDownSuggestion> parentSuggestions,
            string newParentItemId);
    }
}

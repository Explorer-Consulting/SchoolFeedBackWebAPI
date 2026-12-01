using Application.DTOs.Suggestions;
using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;

namespace Application.Services.Interfaces
{
    public interface ISuggestionService
    {
        Task<IReadOnlyList<DropDownSuggestion>> SaveSuggestionsAsync(
            Questionnaire questionnaire,
            IList<QuestionAnswer> answers,
            IList<QuestionTemplate> templates);

        Task NotifyAdminsAsync(string surveyId, IReadOnlyList<DropDownSuggestion> suggestions);

        Task<IReadOnlyList<DropDownSuggestionGroup>> GetGroupedSuggestionsAsync(
            string surveyId,
            SuggestionStatus? status = null);

        Task<SuggestionModerationResultDTO> ApproveSuggestionGroupAsync(
            string surveyId,
            ApproveSuggestionRequestDTO request);

        Task<SuggestionModerationResultDTO> MapSuggestionGroupAsync(
            string surveyId,
            MapSuggestionRequestDTO request);

        Task<SuggestionModerationResultDTO> RejectSuggestionGroupAsync(
            string surveyId,
            RejectSuggestionRequestDTO request);
    }
}
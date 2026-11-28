using FeedBackApp.Core.Model;

namespace Application.Services.Interfaces
{
    public interface ISuggestionService
    {
        Task<IReadOnlyList<DropDownSuggestion>> SaveSuggestionsAsync(
            Questionnaire questionnaire,
            IList<QuestionAnswer> answers,
            IList<QuestionTemplate> templates);
        
       Task NotifyAdminsAsync(string surveyId, IReadOnlyList<DropDownSuggestion> suggestions);
    }
}
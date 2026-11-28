using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;

namespace FeedBackApp.Core.Repositories
{
    public interface ISuggestionRepository
    {
        Task<IReadOnlyList<DropDownSuggestion>> UpsertAsync(IEnumerable<DropDownSuggestion> suggestions);
        Task<IReadOnlyList<DropDownSuggestion>> GetBySurveyAsync(string surveyId, SuggestionStatus? status = null);
    }
}

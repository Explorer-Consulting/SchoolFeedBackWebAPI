using Application.Services.Interfaces;
using FeedBackApp.Core.Email.Configuration;
using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;
using FeedBackApp.Core.Repositories;

namespace Application.Services
{
    public sealed class SuggestionService(
        ISuggestionRepository repo,
        IQuestionnaireRepository questionnaireRepository,
        EmailConfiguration emailConfig,
        ISuggestionNotificationQueue queue) : ISuggestionService
    {
        private readonly IQuestionnaireRepository _questionnaireRepository = questionnaireRepository;
        private readonly EmailConfiguration _emailConfig = emailConfig;
        private readonly ISuggestionNotificationQueue _queue = queue;
        public async Task<IReadOnlyList<DropDownSuggestion>> SaveSuggestionsAsync(
            Questionnaire questionnaire, IList<QuestionAnswer> answers, IList<QuestionTemplate> templates)
        {
            var templatesById = templates.ToDictionary(t => t.Id);
            var answersById = answers
                .GroupBy(a => a.QuestionId)
                .ToDictionary(g => g.Key, g => g.First().Answer);

            var suggestions = new List<DropDownSuggestion>();

            foreach (var answer in answers)
            {
                if (!templatesById.TryGetValue(answer.QuestionId, out var t)) continue;
                if (!DropDownAnswerHelper.IsOtherAnswer(t, answer.Answer)) continue;

                string? parentItemId = null;
                if (t.Type == QuestionType.FilteredDropDown && !string.IsNullOrEmpty(t.ParentQuestionId))
                    parentItemId = answersById.GetValueOrDefault(t.ParentQuestionId);

                suggestions.Add(new DropDownSuggestion
                {
                    Id = $"ddsugg_{questionnaire.Id}_{t.Id}",
                    SurveyId = questionnaire.SurveyId,
                    QuestionId = t.Id,
                    QuestionText = t.Question,
                    ParentItemId = parentItemId,
                    QuestionnaireId = questionnaire.Id,
                    RawText = answer.Answer.Trim(),
                });
            }

            if (suggestions.Count == 0) return [];
            return await repo.UpsertAsync(suggestions);
        }
        public async Task NotifyAdminsAsync(string surveyId, IReadOnlyList<DropDownSuggestion> newOnes)
        {
            if (!Guid.TryParse(surveyId, out var surveyGuid)) return;
            var metadata = await _questionnaireRepository.GetSurveyMetadataAsync(surveyGuid);
            if (metadata is null) return;

            var recipients = !string.IsNullOrWhiteSpace(metadata.CreatedByEmail)
                ? new List<string> { metadata.CreatedByEmail }
                : (_emailConfig.LeaderEmails ?? "")
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList();

            var items = newOnes
                .Select(s => new SuggestionNotificationItem(s.QuestionText, s.RawText))
                .ToList();

            foreach (var to in recipients)
                await _queue.EnqueueAsync(new SuggestionNotification(to, surveyId, metadata.Title, items));
        }
    }
}
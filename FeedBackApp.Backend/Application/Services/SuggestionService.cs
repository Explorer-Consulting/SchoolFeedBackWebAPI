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
                {
                    var rawParent = answersById.GetValueOrDefault(t.ParentQuestionId);
                    parentItemId = string.IsNullOrWhiteSpace(rawParent) ? null : rawParent;
                }

                var rawText = answer.Answer.Trim();

                suggestions.Add(new DropDownSuggestion
                {
                    Id = $"ddsugg_{questionnaire.Id}_{t.Id}",
                    SurveyId = questionnaire.SurveyId,
                    QuestionId = t.Id,
                    QuestionText = t.Question,
                    ParentItemId = parentItemId,
                    QuestionnaireId = questionnaire.Id,
                    RawText = rawText,
                    NormalizedKey = DropDownAnswerHelper.Normalize(rawText),
                });
            }

            if (suggestions.Count == 0) return [];
            return await repo.UpsertAsync(suggestions);
        }

        public async Task<IReadOnlyList<DropDownSuggestionGroup>> GetGroupedSuggestionsAsync(
            string surveyId,
            SuggestionStatus? status = null)
        {
            var suggestions = await repo.GetBySurveyAsync(surveyId, status);
            return GroupSuggestions(suggestions);
        }

        public static IReadOnlyList<DropDownSuggestionGroup> GroupSuggestions(
            IEnumerable<DropDownSuggestion> suggestions)
        {
            return suggestions
                .GroupBy(s => (
                    s.SurveyId,
                    s.QuestionId,
                    ParentItemId: string.IsNullOrWhiteSpace(s.ParentItemId) ? null : s.ParentItemId,
                    NormalizedKey: string.IsNullOrEmpty(s.NormalizedKey)
                        ? DropDownAnswerHelper.Normalize(s.RawText)
                        : s.NormalizedKey))
                .Select(g =>
                {
                    var items = g.OrderBy(x => x.CreatedAt).ToList();
                    var variants = items
                        .GroupBy(x => x.RawText.Trim(), StringComparer.Ordinal)
                        .OrderByDescending(v => v.Count())
                        .ThenBy(v => v.Min(x => x.CreatedAt))
                        .ThenBy(v => v.Key, StringComparer.Ordinal)
                        .Select(v => v.Key)
                        .ToList();

                    var groupStatus = items.Any(x => x.Status == SuggestionStatus.Pending)
                        ? SuggestionStatus.Pending
                        : items[^1].Status;

                    return new DropDownSuggestionGroup
                    {
                        SurveyId = g.Key.SurveyId,
                        QuestionId = g.Key.QuestionId,
                        QuestionText = items[^1].QuestionText,
                        ParentItemId = g.Key.ParentItemId,
                        NormalizedKey = g.Key.NormalizedKey,
                        DisplayText = variants.FirstOrDefault() ?? g.Key.NormalizedKey,
                        Count = items.Count,
                        Status = groupStatus,
                        FirstCreatedAt = items[0].CreatedAt,
                        LastCreatedAt = items[^1].CreatedAt,
                        SuggestionIds = items.Select(x => x.Id).ToList(),
                        QuestionnaireIds = items.Select(x => x.QuestionnaireId).Distinct(StringComparer.Ordinal).ToList(),
                        RawVariants = variants,
                    };
                })
                .OrderByDescending(g => g.Count)
                .ThenByDescending(g => g.LastCreatedAt)
                .ToList();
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
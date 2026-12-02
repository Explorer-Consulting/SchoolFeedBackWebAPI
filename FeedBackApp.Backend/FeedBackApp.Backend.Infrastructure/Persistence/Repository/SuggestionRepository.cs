using FeedBackApp.Backend.Infrastructure.Persistence.Context;
using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;
using FeedBackApp.Core.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FeedBackApp.Backend.Infrastructure.Persistence.Repository
{
    public sealed class SuggestionRepository(AppDBContext db) : ISuggestionRepository
    {
        public async Task<IReadOnlyList<DropDownSuggestion>> UpsertAsync(IEnumerable<DropDownSuggestion> suggestions)
        {
            var toNotify = new List<DropDownSuggestion>();
            var notifiedKeys = new HashSet<(string SurveyId, string QuestionId, string? ParentItemId, string NormalizedKey)>();

            foreach (var s in suggestions)
            {
                if (string.IsNullOrEmpty(s.NormalizedKey))
                    s.NormalizedKey = DropDownAnswerHelper.Normalize(s.RawText);

                s.ParentItemId = string.IsNullOrWhiteSpace(s.ParentItemId) ? null : s.ParentItemId;

                var existing = await db.Set<DropDownSuggestion>().FindAsync(s.Id);
                var newGroupKey = (s.SurveyId, s.QuestionId, s.ParentItemId, s.NormalizedKey);

                if (existing is null)
                {
                    db.Add(s);

                    if (!notifiedKeys.Contains(newGroupKey) && !await GroupExistsAsync(s))
                    {
                        notifiedKeys.Add(newGroupKey);
                        toNotify.Add(s);
                    }
                }
                else if (existing.Status == SuggestionStatus.Pending)
                {
                    var oldParentId = string.IsNullOrWhiteSpace(existing.ParentItemId) ? null : existing.ParentItemId;
                    var oldNormalizedKey = string.IsNullOrEmpty(existing.NormalizedKey)
                        ? DropDownAnswerHelper.Normalize(existing.RawText)
                        : existing.NormalizedKey;

                    var oldGroupKey = (existing.SurveyId, existing.QuestionId, oldParentId, oldNormalizedKey);
                    var contentChanged = existing.RawText != s.RawText
                        || existing.ParentItemId != s.ParentItemId
                        || existing.NormalizedKey != s.NormalizedKey;

                    if (contentChanged)
                    {
                        existing.RawText = s.RawText;
                        existing.ParentItemId = s.ParentItemId;
                        existing.NormalizedKey = s.NormalizedKey;

                        if (oldGroupKey != newGroupKey
                            && !notifiedKeys.Contains(newGroupKey)
                            && !await GroupExistsAsync(existing))
                        {
                            notifiedKeys.Add(newGroupKey);
                            toNotify.Add(existing);
                        }
                    }
                }
            }

            await db.SaveChangesAsync();
            return toNotify;
        }

        public async Task<IReadOnlyList<DropDownSuggestion>> GetBySurveyAsync(
            string surveyId,
            SuggestionStatus? status = null)
        {
            var query = db.Set<DropDownSuggestion>()
                .AsNoTracking()
                .Where(x => x.SurveyId == surveyId);

            if (status.HasValue)
                query = query.Where(x => x.Status == status.Value);

            return await query.ToListAsync();
        }

        public async Task<IReadOnlyList<DropDownSuggestion>> GetPendingGroupAsync(
            string surveyId,
            string questionId,
            string? parentItemId,
            string normalizedKey)
        {
            var targetParent = string.IsNullOrWhiteSpace(parentItemId) ? null : parentItemId;
            var targetKey = DropDownAnswerHelper.Normalize(normalizedKey);

            var candidates = await db.Set<DropDownSuggestion>()
                .AsNoTracking()
                .Where(x => x.SurveyId == surveyId
                         && x.QuestionId == questionId
                         && x.Status == SuggestionStatus.Pending)
                .ToListAsync();

            return candidates
                .Where(x =>
                {
                    var itemParent = string.IsNullOrWhiteSpace(x.ParentItemId) ? null : x.ParentItemId;
                    var itemKey = string.IsNullOrEmpty(x.NormalizedKey)
                        ? DropDownAnswerHelper.Normalize(x.RawText)
                        : x.NormalizedKey;

                    return string.Equals(itemParent, targetParent, StringComparison.Ordinal)
                        && string.Equals(itemKey, targetKey, StringComparison.Ordinal);
                })
                .ToList();
        }

        public async Task<QuestionnaireTemplate?> GetTemplateAsync(string surveyId)
        {
            var templateId = $"questiontemplates_{surveyId}";
            return await db.QuestionnaireTemplates
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == templateId);
        }

        public async Task AddDropDownItemAsync(string surveyId, string questionId, DropDownItem item)
        {
            var templateId = $"questiontemplates_{surveyId}";
            var template = await db.QuestionnaireTemplates.FindAsync(templateId)
                ?? throw new InvalidOperationException($"QuestionnaireTemplate '{templateId}' not found.");

            var question = template.QuestionTemplates.FirstOrDefault(q => q.Id == questionId)
                ?? throw new InvalidOperationException($"Question '{questionId}' not found in template '{templateId}'.");

            if (!question.DropDownItems.Any(x => string.Equals(x.Id, item.Id, StringComparison.Ordinal)))
            {
                question.DropDownItems.Add(new DropDownItem
                {
                    Id = item.Id,
                    Label = item.Label,
                    ParentId = item.ParentId,
                });
            }

            if (Guid.TryParse(surveyId, out var surveyGuid))
            {
                var survey = await db.Surveys.FindAsync(surveyGuid);
                var surveyQuestion = survey?.QuestionTemplates.FirstOrDefault(q => q.Id == questionId);
                if (surveyQuestion is not null
                    && !surveyQuestion.DropDownItems.Any(x => string.Equals(x.Id, item.Id, StringComparison.Ordinal)))
                {
                    surveyQuestion.DropDownItems.Add(new DropDownItem
                    {
                        Id = item.Id,
                        Label = item.Label,
                        ParentId = item.ParentId,
                    });
                }
            }

            await db.SaveChangesAsync();
        }

        public async Task<int> RewriteQuestionnaireAnswersAsync(
            IEnumerable<string> questionnaireIds,
            string questionId,
            string newAnswer)
        {
            var updated = 0;

            foreach (var questionnaireId in questionnaireIds.Distinct(StringComparer.Ordinal))
            {
                var questionnaire = await db.Questionnaires.FindAsync(questionnaireId);
                if (questionnaire is null) continue;

                var answer = questionnaire.QuestionnaireResults
                    .FirstOrDefault(a => string.Equals(a.QuestionId, questionId, StringComparison.Ordinal));

                if (answer is not null && !string.Equals(answer.Answer, newAnswer, StringComparison.Ordinal))
                {
                    answer.Answer = newAnswer;
                    updated++;
                }
            }

            if (updated > 0)
                await db.SaveChangesAsync();

            return updated;
        }

        public async Task UpdateStatusAsync(IEnumerable<string> suggestionIds, SuggestionStatus status)
        {
            var changed = false;

            foreach (var id in suggestionIds.Distinct(StringComparer.Ordinal))
            {
                var suggestion = await db.Set<DropDownSuggestion>().FindAsync(id);
                if (suggestion is null) continue;

                if (string.IsNullOrEmpty(suggestion.NormalizedKey))
                    suggestion.NormalizedKey = DropDownAnswerHelper.Normalize(suggestion.RawText);

                suggestion.Status = status;
                changed = true;
            }

            if (changed)
                await db.SaveChangesAsync();
        }

        private async Task<bool> GroupExistsAsync(DropDownSuggestion candidate)
        {
            var query = db.Set<DropDownSuggestion>()
                .AsNoTracking()
                .Where(x => x.SurveyId == candidate.SurveyId
                         && x.QuestionId == candidate.QuestionId
                         && x.NormalizedKey == candidate.NormalizedKey
                         && x.Id != candidate.Id);

            query = candidate.ParentItemId is null
                ? query.Where(x => x.ParentItemId == null)
                : query.Where(x => x.ParentItemId == candidate.ParentItemId);

            var existingId = await query
                .Select(x => x.Id)
                .FirstOrDefaultAsync();

            return existingId is not null;
        }

        public async Task ReparentPendingChildrenAsync(
            string surveyId,
            IReadOnlyCollection<string> childQuestionIds,
            IReadOnlyList<DropDownSuggestion> parentSuggestions,
            string newParentItemId)
        {
            if (childQuestionIds.Count == 0 || parentSuggestions.Count == 0)
                return;

            var oldAnswers = parentSuggestions.ToDictionary(
                suggestion => suggestion.QuestionnaireId,
                suggestion => suggestion.RawText,
                StringComparer.Ordinal);

            var children = await db.Set<DropDownSuggestion>()
                .Where(suggestion =>
                    suggestion.SurveyId == surveyId &&
                    suggestion.Status == SuggestionStatus.Pending)
                .ToListAsync();

            var changed = false;

            foreach (var child in children)
            {
                if (!childQuestionIds.Contains(child.QuestionId) ||
                    !oldAnswers.TryGetValue(child.QuestionnaireId, out var oldAnswer) ||
                    !string.Equals(
                        child.ParentItemId?.Trim(),
                        oldAnswer,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                child.ParentItemId = newParentItemId;
                changed = true;
            }

            if (changed)
                await db.SaveChangesAsync();
        }
    }
}

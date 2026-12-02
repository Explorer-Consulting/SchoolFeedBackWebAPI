using Application.DTOs.Suggestions;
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

        public async Task<SuggestionModerationResultDTO> ApproveSuggestionGroupAsync(
            string surveyId,
            ApproveSuggestionRequestDTO request)
        {
            if (string.IsNullOrWhiteSpace(request.QuestionId) || string.IsNullOrWhiteSpace(request.NormalizedKey))
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.BadRequest,
                    "questionId and normalizedKey are required.");

            var template = await repo.GetTemplateAsync(surveyId);
            if (template is null)
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.NotFound,
                    $"Survey template for '{surveyId}' not found.");

            var question = template.QuestionTemplates
                .FirstOrDefault(q => string.Equals(q.Id, request.QuestionId, StringComparison.Ordinal));
            if (question is null)
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.NotFound,
                    $"Question '{request.QuestionId}' not found.");

            if (question.Type is not (QuestionType.DropDown or QuestionType.FilteredDropDown))
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.BadRequest,
                    $"Question '{request.QuestionId}' is not a dropdown question.");

            var pending = await repo.GetPendingGroupAsync(
                surveyId,
                request.QuestionId,
                request.ParentItemId,
                request.NormalizedKey);

            if (pending.Count == 0)
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.NotFound,
                    "No pending suggestions found for the specified group.");

            var group = GroupSuggestions(pending)[0];
            var label = string.IsNullOrWhiteSpace(request.Label) ? group.DisplayText : request.Label.Trim();
            if (string.IsNullOrWhiteSpace(label))
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.BadRequest,
                    "Approved dropdown item label cannot be empty.");

            string? resolvedParentId = null;
            if (question.Type == QuestionType.FilteredDropDown)
            {
                resolvedParentId = string.IsNullOrWhiteSpace(request.TargetParentItemId)
                    ? (string.IsNullOrWhiteSpace(request.ParentItemId) ? null : request.ParentItemId.Trim())
                    : request.TargetParentItemId.Trim();

                if (string.IsNullOrWhiteSpace(resolvedParentId))
                    return SuggestionModerationResultDTO.Fail(
                        SuggestionModerationErrorKind.BadRequest,
                        "FilteredDropDown approval requires a valid parentItemId.");

                var parentQuestion = template.QuestionTemplates
                    .FirstOrDefault(q => string.Equals(q.Id, question.ParentQuestionId, StringComparison.Ordinal));

                if (parentQuestion is null
                    || !parentQuestion.DropDownItems.Any(i => string.Equals(i.Id, resolvedParentId, StringComparison.Ordinal)))
                {
                    return SuggestionModerationResultDTO.Fail(
                        SuggestionModerationErrorKind.BadRequest,
                        $"Parent item '{resolvedParentId}' does not exist in parent question '{question.ParentQuestionId}'.");
                }
            }

            var normalizedLabel = DropDownAnswerHelper.Normalize(label);
            var existingByLabel = question.DropDownItems.FirstOrDefault(i =>
                string.Equals(DropDownAnswerHelper.Normalize(i.Label), normalizedLabel, StringComparison.Ordinal)
                && string.Equals(
                    string.IsNullOrWhiteSpace(i.ParentId) ? null : i.ParentId,
                    resolvedParentId,
                    StringComparison.Ordinal));

            if (existingByLabel is not null)
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.BadRequest,
                    $"Dropdown item with label '{existingByLabel.Label}' already exists (id '{existingByLabel.Id}'). Use map instead.");

            string itemId;
            if (!string.IsNullOrWhiteSpace(request.ItemId))
            {
                itemId = request.ItemId.Trim();
                if (question.DropDownItems.Any(i => string.Equals(i.Id, itemId, StringComparison.Ordinal)))
                    return SuggestionModerationResultDTO.Fail(
                        SuggestionModerationErrorKind.BadRequest,
                        $"Dropdown item id '{itemId}' already exists.");
            }
            else
            {
                var existingIds = question.DropDownItems
                    .Select(i => i.Id)
                    .ToHashSet(StringComparer.Ordinal);
                do
                {
                    itemId = $"dd_{Guid.NewGuid():N}"[..11];
                } while (!existingIds.Add(itemId));
            }

            var newItem = new DropDownItem
            {
                Id = itemId,
                Label = label,
                ParentId = resolvedParentId,
            };

            // Write order for Cosmos safety: template first, then questionnaire answers, then suggestion statuses.
            await repo.AddDropDownItemAsync(surveyId, request.QuestionId, newItem);

            var updatedQuestionnaires = await repo.RewriteQuestionnaireAnswersAsync(
                pending.Select(s => s.QuestionnaireId),
                request.QuestionId,
                newItem.Id);

            await repo.ReparentPendingChildrenAsync(
                surveyId,
                template.QuestionTemplates
                    .Where(q => q.ParentQuestionId == request.QuestionId)
                    .Select(q => q.Id)
                    .ToArray(),
                pending,
                newItem.Id);

            await repo.UpdateStatusAsync(
                pending.Select(s => s.Id),
                SuggestionStatus.Approved);

            return new SuggestionModerationResultDTO
            {
                Success = true,
                Message = $"Approved suggestion as '{newItem.Label}' ({newItem.Id}).",
                Status = SuggestionStatus.Approved.ToString(),
                ItemId = newItem.Id,
                ItemLabel = newItem.Label,
                UpdatedSuggestions = pending.Count,
                UpdatedQuestionnaires = updatedQuestionnaires,
            };
        }

        public async Task<SuggestionModerationResultDTO> MapSuggestionGroupAsync(
            string surveyId,
            MapSuggestionRequestDTO request)
        {
            if (string.IsNullOrWhiteSpace(request.QuestionId)
                || string.IsNullOrWhiteSpace(request.NormalizedKey)
                || string.IsNullOrWhiteSpace(request.TargetItemId))
            {
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.BadRequest,
                    "questionId, normalizedKey, and targetItemId are required.");
            }

            var template = await repo.GetTemplateAsync(surveyId);
            if (template is null)
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.NotFound,
                    $"Survey template for '{surveyId}' not found.");

            var question = template.QuestionTemplates
                .FirstOrDefault(q => string.Equals(q.Id, request.QuestionId, StringComparison.Ordinal));
            if (question is null)
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.NotFound,
                    $"Question '{request.QuestionId}' not found.");

            var targetItemId = request.TargetItemId.Trim();
            var targetItem = question.DropDownItems
                .FirstOrDefault(i => string.Equals(i.Id, targetItemId, StringComparison.Ordinal));
            if (targetItem is null)
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.BadRequest,
                    $"Target dropdown item '{targetItemId}' does not exist on question '{request.QuestionId}'.");

            var pending = await repo.GetPendingGroupAsync(
                surveyId,
                request.QuestionId,
                request.ParentItemId,
                request.NormalizedKey);

            if (pending.Count == 0)
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.NotFound,
                    "No pending suggestions found for the specified group.");

            var updatedQuestionnaires = await repo.RewriteQuestionnaireAnswersAsync(
                pending.Select(s => s.QuestionnaireId),
                request.QuestionId,
                targetItem.Id);

            await repo.ReparentPendingChildrenAsync(
                surveyId,
                template.QuestionTemplates
                    .Where(q => q.ParentQuestionId == request.QuestionId)
                    .Select(q => q.Id)
                    .ToArray(),
                pending,
                targetItem.Id);

            await repo.UpdateStatusAsync(
                pending.Select(s => s.Id),
                SuggestionStatus.Mapped);

            return new SuggestionModerationResultDTO
            {
                Success = true,
                Message = $"Mapped suggestion group to '{targetItem.Label}' ({targetItem.Id}).",
                Status = SuggestionStatus.Mapped.ToString(),
                ItemId = targetItem.Id,
                ItemLabel = targetItem.Label,
                UpdatedSuggestions = pending.Count,
                UpdatedQuestionnaires = updatedQuestionnaires,
            };
        }

        public async Task<SuggestionModerationResultDTO> RejectSuggestionGroupAsync(
            string surveyId,
            RejectSuggestionRequestDTO request)
        {
            if (string.IsNullOrWhiteSpace(request.QuestionId) || string.IsNullOrWhiteSpace(request.NormalizedKey))
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.BadRequest,
                    "questionId and normalizedKey are required.");

            var pending = await repo.GetPendingGroupAsync(
                surveyId,
                request.QuestionId,
                request.ParentItemId,
                request.NormalizedKey);

            if (pending.Count == 0)
                return SuggestionModerationResultDTO.Fail(
                    SuggestionModerationErrorKind.NotFound,
                    "No pending suggestions found for the specified group.");

            // Leave QuestionAnswer.Answer untouched so rejected free-text counts as unknown in reports.
            await repo.UpdateStatusAsync(
                pending.Select(s => s.Id),
                SuggestionStatus.Rejected);

            return new SuggestionModerationResultDTO
            {
                Success = true,
                Message = $"Rejected {pending.Count} suggestion(s).",
                Status = SuggestionStatus.Rejected.ToString(),
                UpdatedSuggestions = pending.Count,
                UpdatedQuestionnaires = 0,
            };
        }
    }
}